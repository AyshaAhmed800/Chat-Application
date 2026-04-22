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
    public void AddContact(string name, string instanceId)
    {
        var contact = new Contact { Name = name, InstanceId = instanceId };
        Contacts.Add(contact);
        var config = new IniConfigService();
        config.SaveContact(contact);
    }
    private void AddDebug(string message)
    {
        DebugLines.Add($"[{DateTime.Now:HH:mm:ss}] {message}");
    }
    public void RefreshCurrentMessages()
    {
        OnPropertyChanged(nameof(CurrentMessages));
    }
    public void AutoStart()
    {
        // Read which instance THIS window should use from config
        var config = new IniConfigService();
        string myInstanceId = config.InstanceId; 

        // Try to find and select THIS window's instance
        bool found = false;
        foreach (var inst in Instances)
        {
            if (inst.Name == myInstanceId)
            {
                SelectedInstance = inst;
                found = true;
                break;
            }
        }
        // If not found (first window or config issue), use first instance
        if (!found && Instances.Count > 0)
            SelectedInstance = Instances[0];

        // Set protocol and start server
        SelectedProtocol = "UDP";
        StartServer();
        AddDebug($"AutoStart completed for {SelectedInstance?.Name} on port {SelectedInstance?.LocalPort}");
        if (SelectedProtocol == "TCP")
            ConnectClient();
       
    }
    public static ChatViewModel? Instance { get; private set; }

    public event PropertyChangedEventHandler? PropertyChanged;
    public void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
    private readonly ChatController _controller;

    public ObservableCollection<ChatApplication.Common.ChatMessage> Messages { get; } = new();
    public ObservableCollection<ChatApplication.Common.ChatMessage> CurrentMessages
    {
        get
        {
            // Group Chat mode
            if (SelectedInstance == null && Chats.ContainsKey("GroupChat"))
                return Chats["GroupChat"];

            // Normal instance
            if (SelectedInstance != null && Chats.ContainsKey(SelectedInstance.Name))
                return Chats[SelectedInstance.Name];

            return new ObservableCollection<ChatApplication.Common.ChatMessage>();
        }
    }
    private ObservableCollection<Contact> _contacts = new();
    public ObservableCollection<Contact> Contacts
    {
        get => _contacts;
        set { _contacts = value; OnPropertyChanged(); }
    }
    private Contact? _selectedContact;
    public Contact? SelectedContact
    {
        get => _selectedContact;
        set
        {
            _selectedContact = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CurrentMessages));

            if (value != null)
            {
                foreach (var inst in Instances)
                {
                    if (inst.Name == value.InstanceId)
                    {
                        SelectedInstance = inst;
                        break;
                    }
                }
            }
        }
    }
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
        // Load contacts
        var configFile = new IniConfigService();
        foreach (var contact in configFile.LoadContacts())
        {
            Contacts.Add(contact);
        }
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

