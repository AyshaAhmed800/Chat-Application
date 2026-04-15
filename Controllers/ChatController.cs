using Avalonia.Threading;
using ChatApplication.Common;
using ChatApplication.Models;
using ChatApplication.Network;
using ChatApplication.Views;
using NetMQ;
using Newtonsoft.Json;
using System;
using System.Collections.ObjectModel;
using System.Net;
using System.Threading.Tasks;
using ChatApplication.Converters;
using System.Net.Sockets;
using System.Text;
using System.Diagnostics;
namespace ChatApplication.Controllers;

public sealed class ChatController
{
    private bool _isGroupChatSending = false;
    private ChatViewModel? _viewModel;
    public void SetViewModel(ChatViewModel vm) => _viewModel = vm;

    private readonly ObservableCollection<ChatMessage> _messages;
    private readonly ObservableCollection<string> _debugLines;
    private readonly ObservableCollection<InstanceConfig> _instances;
    private readonly Action<string> _setConnectionStatus;
    private readonly DatabaseHelper _database;


    private readonly IniConfigService _config;
    private UdpMessagingService? _udpService;
    private TcpMessagingService? _tcpService;
    private bool _isServerRunning;
    private ProtoActorService? _protoService;
    private ZmqMessagingService? _zmqService;
    private WebSocketMessagingService? _webSocketService;
    public InstanceConfig? SelectedInstance { get; set; }

    public ChatController(
        ObservableCollection<ChatMessage> messages,
        ObservableCollection<string> debugLines,
        ObservableCollection<InstanceConfig> instances,
        Action<string> setConnectionStatus)
    {
        _config = new IniConfigService();
        _messages = messages;
        _debugLines = debugLines;
        _instances = instances;
        _setConnectionStatus = setConnectionStatus;
        LoadConfig();
        _database = new DatabaseHelper();
        _database.CreateChatMessagesTable();
        LoadMessagesFromDatabase();
    }

    public void StopServerIfRunning()
    {
        if (_isServerRunning) StopServer();
    }

    public async void StartServer(string protocol)
    {
        if (SelectedInstance == null) { AddDebug("No instance selected."); return; }

        if (!TryParsePort(SelectedInstance.LocalPort, out var localPort) ||
            !TryParsePort(SelectedInstance.RemotePort, out var remotePort))
        {
            AddDebug("Invalid port in config.");
            return;
        }

        if (protocol == "UDP")
        {
            _udpService = new UdpMessagingService(
                SelectedInstance.LocalIp, localPort,
                SelectedInstance.RemoteIp, remotePort);
            _udpService.Debug += msg => Dispatcher.UIThread.Post(() => AddDebug(msg));
            _udpService.SilentOpsReceived += (ops, ep) => OnSilentOpsReceived(ops, ep);
            _udpService.PilotReceiptReceived += ops => Dispatcher.UIThread.Post(() => OnPilotReceiptReceived(ops));
            _udpService.StartServer();
        }
        else if (protocol == "TCP")
        {
            _tcpService = new TcpMessagingService(
                SelectedInstance.LocalIp, localPort,
                SelectedInstance.RemoteIp, remotePort);
            _tcpService.Debug += msg => Dispatcher.UIThread.Post(() => AddDebug(msg));
            _tcpService.StartServer();
        }
        else if (protocol == "ProtoActor")
        {
            _protoService = new ProtoActorService();
            _protoService.Start();
            _isServerRunning = true;


        }
        else if (protocol == "zMQ")
        {
            _zmqService = new ZmqMessagingService(
                SelectedInstance.LocalIp, localPort,
                SelectedInstance.RemoteIp, remotePort);
            _zmqService.Debug += msg => Dispatcher.UIThread.Post(() => AddDebug(msg));
            _zmqService.SilentOpsReceived += (ops, ep) => OnSilentOpsReceived(ops, ep);
            _zmqService.PilotReceiptReceived += ops => Dispatcher.UIThread.Post(() => OnPilotReceiptReceived(ops));
            _zmqService.StartServer();
        }
        else if (protocol == "WebSocket")
        {
            _webSocketService = new WebSocketMessagingService();
            _webSocketService.Debug += msg => Dispatcher.UIThread.Post(() => AddDebug(msg));
            _webSocketService.SilentOpsReceived += ops => Dispatcher.UIThread.Post(() => OnSilentOpsReceivedWebSocket(ops));  // ← Calls the method
            _webSocketService.PilotReceiptReceived += ops => Dispatcher.UIThread.Post(() => OnPilotReceiptReceived(ops));
            _ = _webSocketService.StartServer();
        }
        _isServerRunning = true;
      
        _setConnectionStatus($"Online");
    }

    public void StopServer()
    {
        _udpService?.StopServer();
        _tcpService?.StopServer();
        _protoService?.Stop();
        _zmqService?.StopServer();
        _webSocketService?.StopServer();
        _isServerRunning = false;
        _setConnectionStatus("Not connected");
        AddDebug("Server stopped.");
    }

    public void ConnectClient(string protocol)
    {
        if (protocol == "TCP")
        {
            _tcpService?.ConnectClient();
            AddDebug("TCP client connecting...");
        }
        else
        {
            AddDebug("UDP is connectionless — ready to send.");
        }
    }

    public void DisconnectClient(string protocol)
    {
        if (protocol == "TCP")
        {
            _tcpService?.DisconnectClient();
            AddDebug("TCP client disconnected.");
        }
    }

    public async void SendMessage(string text, string remote, bool pilotRequest = false)
    {
        // GROUP CHAT - Send to ALL instances
        if (SelectedInstance == null && !_isGroupChatSending)
        {
            _isGroupChatSending = true;
            AddDebug($"=== GROUP CHAT START ===");
            AddDebug($"Total instances: {_instances.Count}");
            foreach (var instance in _instances)
            {
                if (SelectedInstance != null && instance.Name == SelectedInstance?.Name)
                {
                    AddDebug($"SKIPPED: {instance.Name} (self)");
                    continue;
                }
                AddDebug($"=== SENDING to {instance.Name} | LocalPort: {instance.LocalPort} | RemoteIp: {instance.RemoteIp}");
                var msgId = Guid.NewGuid().ToString();
                var newOps = new SilentOps
                {
                    ID = msgId,
                    Name = instance.Name,
                    IsSent = true,
                    IsReceivedByMachine = false,
                    IsReadByPilot = false,
                    PilotReceiptRequest = pilotRequest ? 1 : 0,
                    PilotReceiptResponse = null,
                    Text = text
                };

                var newJson = JsonConvert.SerializeObject(newOps);
                string newProtocol = SelectOptimalProtocol(text);

                // DIRECT UDP SEND
                if (newProtocol == "UDP")
                {
                    try
                    {
                        int port = int.Parse(instance.LocalPort);
                        AddDebug($"UDP SENDING to {instance.Name} on port {port}");
                        using (var udpClient = new UdpClient())
                        {
                            var bytes = Encoding.UTF8.GetBytes(newJson);
                            await udpClient.SendAsync(bytes, bytes.Length, instance.LocalIp, port);
                            AddDebug($"Group Chat UDP sent to {instance.Name}:{port}");
                        }
                    }
                    catch (Exception ex)
                    {
                        AddDebug($"Failed UDP send to {instance.Name}: {ex.Message}");
                    }
                }
                else if (newProtocol == "TCP")
                {
                    try
                    {
                        using (var tcpClient = new TcpClient())
                        {
                            await tcpClient.ConnectAsync(instance.RemoteIp, int.Parse(instance.LocalPort));
                            using (var stream = tcpClient.GetStream())
                            {
                                var bytes = Encoding.UTF8.GetBytes(newJson);
                                await stream.WriteAsync(bytes, 0, bytes.Length);
                            }
                            AddDebug($"Group Chat TCP sent to {instance.Name}");
                        }
                    }
                    catch (Exception ex)
                    {
                        AddDebug($"Failed TCP send to {instance.Name}: {ex.Message}");
                        AddDebug($"=== GROUP CHAT END ===");
                    }
                }
                // Add other protocols if needed
            }

            // Create ONE local bubble for Group Chat
            Dispatcher.UIThread.Post(() =>
            {
                if (_viewModel == null) return;

                string name = "GroupChat";

                if (!_viewModel.Chats.ContainsKey(name))
                    _viewModel.Chats[name] = new ObservableCollection<ChatMessage>();

                var chatMessage = new ChatMessage
                {
                    Text = text,
                    TimeStamp = DateTime.Now,
                    IsOwn = true,
                    Remote = "All Instances",
                    MessageId = Guid.NewGuid().ToString(),
                    Status = ChatMessage.MessageStatus.Sent,
                    sTTN = DateTime.Now.ToString("HH:mm:ss.fff"),
                };

                chatMessage.Metadata.UpdateMachineReceipt(MachineReceipt.SingleTick);
                _viewModel.Chats[name].Add(chatMessage);
                _database.SaveChatMessage(chatMessage);
            });

            _isGroupChatSending = false;
            return;
        }

        // NORMAL SINGLE INSTANCE SEND (existing code - keep as is)
        var messageId = Guid.NewGuid().ToString();
        var ops = new SilentOps
        {
            ID = messageId,
            Name = SelectedInstance?.Name ?? "InstanceA",
            IsSent = true,
            IsReceivedByMachine = false,
            IsReadByPilot = false,
            PilotReceiptRequest = pilotRequest ? 1 : 0,
            PilotReceiptResponse = null,
            Text = text
        };

        var json = JsonConvert.SerializeObject(ops);
        string protocol = SelectOptimalProtocol(text);
        AddDebug($"Auto-selected protocol: {protocol} for message: {text.Substring(0, Math.Min(30, text.Length))}...");

        if (protocol == "UDP")
        {
            if (_udpService == null) { AddDebug("UDP service not started"); return; }
            _udpService.Send(json);
        }
        else if (protocol == "TCP")
        {
            if (_tcpService == null) { AddDebug("TCP service not started"); return; }
            _tcpService.Send(json);
        }
        else if (protocol == "ProtoActor")
        {
            if (_protoService == null) { AddDebug("ProtoActor not started"); return; }
            _protoService.Send(json);
        }
        else if (protocol == "zMQ")
        {
            if (_zmqService == null) { AddDebug("zMQ service not started"); return; }
            _zmqService.Send(json);
        }
        else if (protocol == "WebSocket")
        {
            if (_webSocketService == null) { AddDebug("WebSocket not started"); return; }
            await _webSocketService.Send(json);
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (_viewModel == null) return;

            string name = SelectedInstance?.Name ?? "Unknown";

            if (!_viewModel.Chats.ContainsKey(name))
                _viewModel.Chats[name] = new ObservableCollection<ChatMessage>();

            var chatMessage = new ChatMessage
            {
                Text = text,
                TimeStamp = DateTime.Now,
                IsOwn = true,
                Remote = remote,
                MessageId = messageId,
                Status = ChatMessage.MessageStatus.Sent,
                sTTN = DateTime.Now.ToString("HH:mm:ss.fff"),
            };

            chatMessage.Metadata.ID = messageId;
            chatMessage.Metadata.Name = ops.Name;
            chatMessage.Metadata.PilotReceiptRequest = ops.PilotReceiptRequest == 1;
            chatMessage.Metadata.UpdateMachineReceipt(MachineReceipt.SingleTick);

            _viewModel.Chats[name].Add(chatMessage);
            _database.SaveChatMessage(chatMessage);

            if (protocol == "UDP" && _udpService != null)
            {
                chatMessage.Metadata.StartUdpAckTimeout(() =>
                {
                    try { _udpService.Send(json); }
                    catch { }
                });
            }
        });
    }
    private string SelectOptimalProtocol(string text)
    {
        // WebSockets for real-time/live updates
        if (text.Contains("LIVE") || text.Contains("REALTIME") || text.Contains("STREAM"))
            return "WebSocket";

        // zMQ for multi-receiver distribution
        if (text.Contains("BROADCAST") || text.Contains("@all") || text.Contains("EVERYONE"))
            return "zMQ";

        // ProtoActor for emergency/high priority
        if (text.Contains("URGENT") || text.Contains("EMERGENCY") || text.Contains("MAYDAY"))
            return "ProtoActor";

        // TCP for large, reliable delivery
        if (text.Length > 1000)
            return "TCP";

        // UDP default for fast, normal messages
        return "UDP";
    }
    public void SendPilotResponse(string protocol, ChatMessage message, int response)
    {
        if (message == null) return;

        var ops = new SilentOps
        {
            ID = message.MessageId, 
            Name = SelectedInstance?.Name ?? "InstanceA",
            IsSent = true,
            IsReceivedByMachine = true,  
            IsReadByPilot = response == 1,
            PilotReceiptRequest = message.Metadata.PilotReceiptRequest ? 1 : 0, 
            PilotReceiptResponse = response,
            sTTN = DateTime.Now.ToString("HH:mm:ss.fff")
        };

        var json = JsonConvert.SerializeObject(ops);

        if (protocol == "UDP")
        {
            if (_udpService != null) _udpService.Send(json);
            else AddDebug("UDP service not started");
        }
        else if (protocol == "TCP")
        {
            if (_tcpService != null) _tcpService.Send(json);
            else AddDebug("TCP service not started");
        }
        else if (protocol == "ProtoActor")
        {
            if (_protoService != null) _protoService.Send(json);
            else AddDebug("ProtoActor not started");
        }

        // update local message state
        message.Metadata.UpdatePilotReceipt(response == 1);
    }
   private void OnSilentOpsReceivedWebSocket(SilentOps ops)
    {
        var fakeEndpoint = new IPEndPoint(IPAddress.Parse("127.0.0.1"), 9006);
        OnSilentOpsReceived(ops, fakeEndpoint);
    }
    private void OnSilentOpsReceived(SilentOps ops, IPEndPoint from)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_viewModel == null) return;

            // Determine chat name
            string chatName;
            if (_viewModel.SelectedInstance == null)
            {
                chatName = "GroupChat";
            }
            else
            {
                chatName = ops.Name;
                if (string.IsNullOrWhiteSpace(chatName))
                    chatName = $"Instance_{from.Port}";
            }

            // Create chat collection if not exists
            if (!_viewModel.Chats.ContainsKey(chatName))
                _viewModel.Chats[chatName] = new ObservableCollection<ChatMessage>();

            var chat = _viewModel.Chats[chatName];

            // Check for duplicate
            ChatMessage? existingMsg = null;
            foreach (var m in chat)
            {
                if (m.MessageId == ops.ID)
                {
                    existingMsg = m;
                    break;
                }
            }

            if (existingMsg == null)
            {
                var newMsg = new ChatMessage
                {
                    Text = ops.Text ?? "",
                    TimeStamp = DateTime.Now,
                    IsOwn = false,
                    Remote = (chatName == "GroupChat") ? $"Group Chat [{from.Port}]" : ops.Name,
                    MessageId = ops.ID,
                    dTTN = DateTime.Now.ToString("HH:mm:ss.fff")
                };
                chat.Add(newMsg);
                _database.SaveChatMessage(newMsg);

                // Force UI refresh
                _viewModel.RefreshCurrentMessages();
            }
            else
            {
                // Update existing message metadata
                existingMsg.Metadata.Name = ops.Name;
                existingMsg.Metadata.PilotReceiptRequest = ops.PilotReceiptRequest == 1;

                if (ops.IsSent) existingMsg.Metadata.UpdateMachineReceipt(MachineReceipt.SingleTick);
                if (ops.IsReceivedByMachine) existingMsg.Metadata.UpdateMachineReceipt(MachineReceipt.DoubleTick);
                if (ops.IsReadByPilot) existingMsg.Metadata.UpdateMachineReceipt(MachineReceipt.BlueTick);

                if (ops.IsReadByPilot)
                    existingMsg.Status = ChatMessage.MessageStatus.Read;
                else if (ops.IsReceivedByMachine)
                    existingMsg.Status = ChatMessage.MessageStatus.Delivered;
            }
        });
    }
    private void OnPilotReceiptReceived(SilentOps ops)
    {
        if (_viewModel == null) return;

        var name = !string.IsNullOrWhiteSpace(ops.Name) ? ops.Name : "Unknown";
        if (!_viewModel.Chats.ContainsKey(name)) return;

        var chat = _viewModel.Chats[name];
        foreach (var m in chat)
        {
            if (m.MessageId == ops.ID)
            {
                if (ops.PilotReceiptResponse.HasValue)
                {
                    m.Metadata.UpdatePilotReceipt(ops.PilotReceiptResponse == 1);
                }
                break;
            }
        }
    }
    public void AutoStartServer()
    {
        // Auto-start server with UDP protocol on first instance
        if (SelectedInstance != null && !_isServerRunning)
        {
            StartServer("UDP");  //Auto start with UDP as Default
        }
    }

    private void LoadConfig()
    {
        _instances.Clear();
        foreach (var inst in _config.LoadInstances())
            _instances.Add(inst);
        SelectedInstance = _instances.Count > 0 ? _instances[0] : null;
    }

    private void AddDebug(string message)
        => _debugLines.Add($"[{DateTime.UtcNow:HH:mm:ss}] {message}");

    private static bool TryParsePort(string input, out int port)
        => int.TryParse(input, out port) && port > 0 && port <= 65535;

private void LoadMessagesFromDatabase()
    {
        if (_viewModel == null) return;

        var savedMessages = _database.LoadChatMessages();
        foreach (var msg in savedMessages)
        {
            string name = msg.Sender;
            if (!_viewModel.Chats.ContainsKey(name))
                _viewModel.Chats[name] = new ObservableCollection<ChatMessage>();
            _viewModel.Chats[name].Add(msg);
        }
    }
}     

