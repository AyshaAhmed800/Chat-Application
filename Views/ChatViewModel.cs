using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Collections.Specialized;
using System.Threading.Tasks;
using Avalonia.Threading;
using ChatApplication.Common;
using ChatApplication.Controllers;

namespace ChatApplication.Views;

public sealed class ChatViewModel : INotifyPropertyChanged
{
    public void AutoStart()
    {
        // Auto-select first instance
        if (Instances.Count > 0 && SelectedInstance == null)
            SelectedInstance = Instances[0];

        // Set the protocol you want (UDP as default)
        SelectedProtocol = "UDP";  // ← Set the property first

        // Auto-start server (no parameter needed)
        StartServer();  // THIS IS CORRECT

        // Auto-connect if TCP (not needed for UDP)
        if (SelectedProtocol == "TCP")
            ConnectClient();
    }
    public static ChatViewModel? Instance { get; private set; }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
    private readonly ChatController _controller;

    public ObservableCollection<ChatApplication.Common.ChatMessage> Messages { get; } = new();
    public ObservableCollection<ChatApplication.Common.ChatMessage> CurrentMessages =>
    SelectedInstance != null && Chats.ContainsKey(SelectedInstance.Name)
        ? Chats[SelectedInstance.Name]
        : new ObservableCollection<ChatApplication.Common.ChatMessage>();
    public ObservableCollection<string> DebugLines { get; } = new();

    public ObservableCollection<InstanceConfig> Instances { get; } = new();
    public List<string> Protocols { get; } = new() { "UDP", "TCP", "ProtoActor"};

    // Pilot receipt commands (Yes/No)
    public ICommand PilotYesCommand { get; }
    public ICommand PilotNoCommand { get; }

    private string selectedProtocol = "UDP";
    public string SelectedProtocol
    {
        get => selectedProtocol;
        set
        {
            if (selectedProtocol == value) return;
            _controller.StopServerIfRunning();
            selectedProtocol = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsTcp));
        }
    
    }

    public bool IsTcp => selectedProtocol == "TCP";

    private InstanceConfig? selectedInstance;
    public InstanceConfig? SelectedInstance
    {
        get => selectedInstance;
        set
        {
            selectedInstance = value;
            _controller.SelectedInstance = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CurrentMessages));
        }
    }

    private string messageText = "";
    public string MessageText
    {
        get => messageText;
        set { messageText = value; OnPropertyChanged(); }
    }

    private bool requestPilotReceipt = false;
    public bool RequestPilotReceipt
    {
        get => requestPilotReceipt;
        set { requestPilotReceipt = value; OnPropertyChanged(); }
    }

    private string connectionStatus = "Ready";
    public string ConnectionStatus
    {
        get => connectionStatus;
        set { connectionStatus = value; OnPropertyChanged(); }
    }
    public Dictionary<string, ObservableCollection<ChatMessage>> Chats { get; } = new();

    public ChatViewModel()
    {
        // Set global instance
        Instance = this;

        // Initialize controller
        _controller = new ChatController(Messages, DebugLines, Instances,
            status => ConnectionStatus = status);
        _controller.SetViewModel(this);
        // Sync initial selected instance
        selectedInstance = _controller.SelectedInstance;

        // Create chats for all instances loaded from config
        foreach (var inst in Instances)
        {
            if (!Chats.ContainsKey(inst.Name))
                Chats[inst.Name] = new ObservableCollection<ChatMessage>();
        }

        // Keep chats in sync if instances change
        Instances.CollectionChanged += Instances_CollectionChanged;

        PilotYesCommand = new RelayCommand(async p =>
        {
            if (p is ChatMessage cm)
                await Task.Run(() => _controller.SendPilotResponse(SelectedProtocol, cm, 1));
        });

        PilotNoCommand = new RelayCommand(async p =>
        {
            if (p is ChatMessage cm)
                await Task.Run(() => _controller.SendPilotResponse(SelectedProtocol, cm, 0));
        });

        // Auto-start server on load
        Dispatcher.UIThread.Post(() => _controller.AutoStartServer(), DispatcherPriority.Loaded);
    }

    public void StartServer() => _controller.StartServer(selectedProtocol);
    public void StopServer() => _controller.StopServer();
    public void ConnectClient() => _controller.ConnectClient(selectedProtocol);
    public void DisconnectClient() => _controller.DisconnectClient(selectedProtocol);

    public void SendMessage()
    {
        var text = MessageText.Trim();
        if (string.IsNullOrEmpty(text)) return;

        MessageText = "";

        var remote = SelectedInstance == null ? "" : $"{SelectedInstance.RemoteIp}:{SelectedInstance.RemotePort}";
        _controller.SendMessage(text, remote, RequestPilotReceipt);

        var name = SelectedInstance?.Name ?? "Unknown";

        if (!Chats.ContainsKey(name))
            Chats[name] = new ObservableCollection<ChatMessage>();


    }

    private void Instances_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
        {
            foreach (InstanceConfig inst in e.NewItems)
            {
                if (!Chats.ContainsKey(inst.Name))
                    Chats[inst.Name] = new ObservableCollection<ChatMessage>();
            }
        }
    }

    // Simple relay command
    private class RelayCommand : ICommand
    {
        private readonly Action<object?> _execute;
        public RelayCommand(Action<object?> execute) => _execute = execute;
        public event EventHandler? CanExecuteChanged;
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => _execute(parameter);
    }
}

