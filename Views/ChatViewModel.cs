using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using ChatApplication.Common;
using ChatApplication.Controllers;

namespace ChatApplication.Views;

public sealed class ChatViewModel : INotifyPropertyChanged
{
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

    private string connectionStatus = "Not connected";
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

        // Initialize chats 
        Chats["Muizz"] = new ObservableCollection<ChatMessage>();
        Chats["Aysha"] = new ObservableCollection<ChatMessage>();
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
        _controller.SendMessage(selectedProtocol, text, remote);

        var name = SelectedInstance?.Name ?? "Unknown";

        if (!Chats.ContainsKey(name))
            Chats[name] = new ObservableCollection<ChatMessage>();

       
    }
}

