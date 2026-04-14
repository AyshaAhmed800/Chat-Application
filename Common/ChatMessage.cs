using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;

namespace ChatApplication.Common
{
    public sealed class ChatMessage : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        private string _text = string.Empty;
        public string Text { get => _text; set { if (_text == value) return; _text = value; OnPropertyChanged(nameof(Text)); } }

        private DateTime _timeStamp;
        public DateTime TimeStamp { get => _timeStamp; set { if (_timeStamp == value) return; _timeStamp = value; OnPropertyChanged(nameof(TimeStamp)); } }

        private string _remote = string.Empty;
        public string Remote { get => _remote; set { if (_remote == value) return; _remote = value; OnPropertyChanged(nameof(Remote)); } }

        private bool _isOwn;
        public bool IsOwn { get => _isOwn; set { if (_isOwn == value) return; _isOwn = value; OnPropertyChanged(nameof(IsOwn)); OnPropertyChanged(nameof(IsSent)); OnPropertyChanged(nameof(IsReceived)); } }

        // UI uses these
        public bool IsSent => IsOwn;
        public bool IsReceived => !IsOwn;

        private string _messageId = Guid.NewGuid().ToString();
        public string MessageId { get => _messageId; set { if (_messageId == value) return; _messageId = value; OnPropertyChanged(nameof(MessageId)); } }

        private MessageStatus _status = MessageStatus.Sent;
        public MessageStatus Status { get => _status; set { if (_status == value) return; _status = value; OnPropertyChanged(nameof(Status)); } }

        private string _sTTN = string.Empty;
        public string sTTN
        {
            get => _sTTN;
            set { _sTTN = value; OnPropertyChanged(nameof(sTTN)); }
        }

        private string _dTTN = string.Empty;
        public string dTTN
        {
            get => _dTTN;
            set { _dTTN = value; OnPropertyChanged(nameof(dTTN)); }
        }

        private string _sender = string.Empty;
        public string Sender
        {
            get => _sender;
            set { _sender = value; OnPropertyChanged(nameof(Sender)); }
        }
        private string _receiver = string.Empty;
        public string Receiver
        {
            get => _receiver;
            set { _receiver = value; OnPropertyChanged(nameof(Receiver)); }
        }
        // Silent Ops metadata for machine and pilot receipts
        private MessageMetadata _metadata = new MessageMetadata();
        public MessageMetadata Metadata { get => _metadata; set { if (_metadata == value) return; _metadata = value; OnPropertyChanged(nameof(Metadata)); } }
        // ADD THESE PROPERTIES HERE:
        private string _id = Guid.NewGuid().ToString();
        public string Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(nameof(Id)); }
        }

        public enum MessageStatus
        {
            Sent,
            Delivered,
            Read
        }
    }

    // Carries the Silent Ops metadata described by the user. This object can be
    // serialized to/from JSON and contains events to notify the UI asynchronously.

    public class MessageMetadata : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        // Unique message identifier
        private string _id = string.Empty;
        public string ID { get => _id; set { if (_id == value) return; _id = value; OnPropertyChanged(nameof(ID)); } }

        // Sender or message tag
        private string _name = string.Empty;
        public string Name { get => _name; set { if (_name == value) return; _name = value; OnPropertyChanged(nameof(Name)); } }

        // Machine receipt "ticks" (automatic)
        private MachineReceipt _messageReceipt = MachineReceipt.None;
        public MachineReceipt MessageReceipt { get => _messageReceipt; private set { if (_messageReceipt == value) return; _messageReceipt = value; OnPropertyChanged(nameof(MessageReceipt)); } }

        // Pilot receipt request (1 = request acknowledgement, 0 = no request)
        private bool _pilotReceiptRequest = false;
        public bool PilotReceiptRequest { get => _pilotReceiptRequest; set { if (_pilotReceiptRequest == value) return; _pilotReceiptRequest = value; OnPropertyChanged(nameof(PilotReceiptRequest)); } }

        // Pilot receipt response: null = no response yet, true = accept, false = reject
        private bool? _pilotReceiptResponse = null;
        public bool? PilotReceiptResponse { get => _pilotReceiptResponse; private set { if (_pilotReceiptResponse == value) return; _pilotReceiptResponse = value; OnPropertyChanged(nameof(PilotReceiptResponse)); } }

        // Events raised when receipts change so UI can update asynchronously
        public event Action<MessageMetadata, MachineReceipt>? MachineReceiptChanged;
        public event Action<MessageMetadata, bool?>? PilotReceiptChanged;

        // Internal cancellation for UDP resend timeout
        private CancellationTokenSource? _udpAckCts;

        // Update machine receipt (ticks). Cancels UDP retry timeout when we reach DoubleTick.
        public void UpdateMachineReceipt(MachineReceipt newReceipt)
        {
            if (newReceipt <= MessageReceipt) return;
            MessageReceipt = newReceipt;
            if (MessageReceipt >= MachineReceipt.DoubleTick)
            {
                _udpAckCts?.Cancel();
                _udpAckCts = null;
            }
            MachineReceiptChanged?.Invoke(this, MessageReceipt);
            // also notify via INotifyPropertyChanged
            OnPropertyChanged(nameof(MessageReceipt));
        }

        // Pilot (human) response setter
        public void UpdatePilotReceipt(bool? response)
        {
            PilotReceiptResponse = response;
            PilotReceiptChanged?.Invoke(this, PilotReceiptResponse);
            // also notify
            OnPropertyChanged(nameof(PilotReceiptResponse));
        }

        // Starts a 5 second UDP acknowledgement timeout. If a DoubleTick isn't
        // received within the timeout, the provided resend callback will be invoked.
        // The method is safe to call multiple times; previous timeout will be cancelled.
        public void StartUdpAckTimeout(Action resendAction)
        {
            _udpAckCts?.Cancel();
            _udpAckCts = new CancellationTokenSource();
            var token = _udpAckCts.Token;

            // Fire-and-forget the watcher; UI or caller should handle exceptions from resendAsync.
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), token).ConfigureAwait(false);
                }
                catch (TaskCanceledException)
                {
                    return;
                }

                if (token.IsCancellationRequested) return;

                // If we still haven't reached DoubleTick, attempt resend
                if (MessageReceipt < MachineReceipt.DoubleTick)
                {
                    try
                    {
                        // Run resend action on threadpool
                        System.Threading.Tasks.Task.Run(() =>
                        {
                            try { resendAction(); } catch { }
                        });
                    }
                    catch
                    {
                        // swallow; caller can observe state via events
                    }
                }
            }, token);
        }
    }

    public enum MachineReceipt
    {
        None = 0,
        SingleTick = 1,
        DoubleTick = 2,
        BlueTick = 3 // opened/processed
    }

    // Simple participant representation for instances A..E
    // Simple participant representation for instances A..E
    public class Participant
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }
    // Group chat representation
    public class GroupChat
    {
        public string GroupId { get; set; } = Guid.NewGuid().ToString();
        public List<Participant> Members { get; set; } = new List<Participant>();

        // Helper to create default instances A..E
        public static GroupChat CreateDefaultGroup()
        {
            return new GroupChat
            {
                Members = new List<Participant>
                {
                new Participant { Id = "A", Name = "A" },
                new Participant { Id = "B", Name = "B" },
                new Participant { Id = "C", Name = "C" },
                new Participant { Id = "D", Name = "D" },
                new Participant { Id = "E", Name = "E" }
                }
            };
        }
    }
}