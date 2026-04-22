using ActiproSoftware.UI.Avalonia.Themes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using ChatApplication.Common;
using ChatApplication.Views;
using Database;
using System;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Windows.Input;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Collections.ObjectModel;

namespace ChatApplication;

public partial class WindowMain : Window
{
    public ChatView ChatView = new ChatView();
    public DatabaseHelper databaseHelper = new DatabaseHelper();
    public ICommand SelectInstanceCommand { get; }
  
    public WindowMain()
    {
        
        SelectInstanceCommand = new RelayCommand(instance =>
        {
            if (instance is InstanceConfig config)
            {
                var vm = ChatViewModel.Instance;
                if (vm != null)
                    vm.SelectedInstance = config;
                HighlightSelectedInstance(config.Name);
            }
        });
       
        InitializeComponent();
        DataContext = ChatViewModel.Instance;
        setApplicationVersioninTitle();
        Globals.InitConfigs();
        // Set the chat view in the ContentControl
        var contentControl = this.FindControl<ContentControl>("transitionControl");
        if (contentControl != null)
            contentControl.Content = ChatView;
    }
    private void setApplicationVersioninTitle()
    {
        try
        {
            // Just set simple version without any complex assembly reading
            versionTextBlock.Text = "v1.0";

        }
        catch (Exception)
        {
            versionTextBlock.Text = "v1.0";

        }
    }
    private void ApplicationButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (splitView != null)
            splitView.IsPaneOpen = !splitView.IsPaneOpen;
    }

    private void OnViewMenuOpening(object? sender, EventArgs e)
    {
        // Menu opening logic if needed
    }
    private void HighlightSelectedInstance(string selectedInstanceName)
    {
        var itemsControl = this.FindControl<ItemsControl>("InstancesListControl");
        if (itemsControl == null) return;

        // Get all buttons directly from ItemsControl using LogicalTree
        var buttons = itemsControl.GetLogicalDescendants().OfType<Button>();

        foreach (var btn in buttons)
        {
            if (btn.Content?.ToString() == selectedInstanceName)
            {
                btn.Background = new SolidColorBrush(Color.Parse("#F0F0F0"));
                btn.Foreground = new SolidColorBrush(Color.Parse("#080808"));
                btn.FontWeight = FontWeight.Bold;
            }
            else
            {
                btn.Background = null;
                btn.Foreground = null;
                btn.FontWeight = FontWeight.Normal;
            }
        }
    }
    private void NewInstance_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            var vm = ChatViewModel.Instance;
            if (vm == null) return;

            // Find next available instance name by checking all sections in config
            var config = new IniConfigService();
            var existingNames = vm.Instances.Select(i => i.Name).ToList();

            // Find smallest available number/letter
            string? nextInstance = null;
            int nextPort = 9000;

            // Check ports from 9000 upwards
            for (int port = 9000; port < 9100; port++)
            {
                string candidateName = $"Instance{port - 9000}";
                if (!existingNames.Contains(candidateName))
                {
                    nextInstance = candidateName;
                    nextPort = port;
                    break;
                }
            }

            if (nextInstance == null)
            {
                statusTextBlock.Text = "Maximum instances reached";
                return;
            }

            // Create new instance
            var newInstance = new InstanceConfig
            {
                Name = nextInstance,
                LocalIp = "127.0.0.1",
                LocalPort = nextPort.ToString(),
                RemoteIp = "127.0.0.1",
                RemotePort = (nextPort + 1).ToString()
            };

            // Save to config
            var allInstances = vm.Instances.ToList();
            allInstances.Add(newInstance);
            config.SaveInstances(allInstances);
            config.SetInstanceId(nextInstance);

            // Launch new window
            var fileName = Process.GetCurrentProcess().MainModule?.FileName;
            if (!string.IsNullOrEmpty(fileName))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = fileName,
                    UseShellExecute = true
                });
                statusTextBlock.Text = $"Launched {nextInstance} on port {nextPort}";
            }
        }
        catch (Exception ex)
        {
            statusTextBlock.Text = $"Failed: {ex.Message}";
        }
    }
    private void OnHover(object? sender, PointerEventArgs e)
    {
        if (sender is Button btn)
        {
            if (Application.Current.TryFindResource("Container2BorderBrush", out var brush))
                btn.Background = brush as IBrush;
            else
                btn.Background = new SolidColorBrush(Color.Parse("#5A8878"));
        }
    }

    private void OnLeave(object? sender, PointerEventArgs e)
    {
        if (sender is Button btn)
        {
            btn.Background = null;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        var notificationManager = new WindowNotificationManager(TopLevel.GetTopLevel(this));
        if (notificationManager != null && ViewModel != null)
            ViewModel.MessageService = new NotificationMessageService(notificationManager);

        base.OnAttachedToVisualTree(e);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);

        if (!e.Handled)
        {
            switch (e.InitialPressMouseButton)
            {
                case MouseButton.XButton1:
                    ViewModel?.NavigateViewBackward();
                    break;
                case MouseButton.XButton2:
                    ViewModel?.NavigateViewForward();
                    break;
            }
        }
    }
    private void SelectingItemsControl_OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        // Handle sidebar selection if needed
    }
    public ApplicationViewModel? ViewModel
    {
        get => DataContext as ApplicationViewModel;
        set => DataContext = value;
    }
    private async void AddContact_Click(object? sender, RoutedEventArgs e)
    {
        var vm = ChatViewModel.Instance;
        if (vm == null) return;

        // Show input dialog for contact name
        string? name = await ShowInputDialog("Add Contact", "Enter contact name:");

        if (string.IsNullOrWhiteSpace(name))
            return;

        // Find next available ID
        int nextId = vm.Contacts.Count + 1;
        string contactId = $"Contact{nextId}";
        int port = 9100 + nextId;

        var contact = new Contact
        {
            Name = name,
            InstanceId = contactId,
            LocalPort = port.ToString(),
            IsOnline = true
        };

        var newList = new ObservableCollection<Contact>(vm.Contacts);
        newList.Add(contact);
        vm.Contacts = newList;
        System.Diagnostics.Debug.WriteLine($"Contacts count after add: {vm.Contacts.Count}");
        foreach (var c in vm.Contacts)
        {
            System.Diagnostics.Debug.WriteLine($"Contact: {c.Name}");
        }
        // AUTO-SELECT the new contact
        vm.SelectedContact = contact;

        // Force UI refresh
        vm.RefreshCurrentMessages();
        // Save to config
        var config = new IniConfigService();
        config.SaveContact(contact);

        // Create instance for this contact
        var newInstance = new InstanceConfig
        {
            Name = contactId,
            LocalIp = "127.0.0.1",
            LocalPort = port.ToString(),
            RemoteIp = "127.0.0.1",
            RemotePort = (port + 1).ToString()
        };
        vm.Instances.Add(newInstance);
        config.SaveInstances(vm.Instances.ToList());

        statusTextBlock.Text = $"Added contact: {name}";
    }

    private async Task<string?> ShowInputDialog(string title, string prompt)
    {
        var dialog = new TextBox { Width = 300 };
        var stack = new StackPanel { Children = { new TextBlock { Text = prompt, Margin = new Thickness(0, 0, 0, 10) }, dialog } };
        var window = new Window
        {
            Title = title,
            Content = stack,
            Width = 350,
            Height = 150,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var okButton = new Button { Content = "OK", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, Margin = new Thickness(0,10,0,0), Width = 80 };
        okButton.Click += (s, _) => window.Close(dialog.Text);
        stack.Children.Add(okButton);

        var result = await window.ShowDialog<string?>(this);
        return result;
    }
    private void ContactButton_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is Contact contact)
        {
            var vm = ChatViewModel.Instance;
            if (vm != null)
            {
                vm.SelectedContact = contact;
                statusTextBlock.Text = $"Chatting with {contact.Name}";
            }
        }
    }
    private void GroupChat_Click(object? sender, RoutedEventArgs e)
    {
        var vm = ChatViewModel.Instance;
        if (vm == null) return;
        vm.SelectedInstance = null;
        statusTextBlock.Text = "Group Chat Mode - All Instances";

        // Reset all highlights
        var itemsControl = this.FindControl<ItemsControl>("InstancesListControl");
        if (itemsControl == null) return;

        var buttons = itemsControl.GetLogicalDescendants().OfType<Button>();
        foreach (var btn in buttons)
        {
            btn.Background = null;
            btn.Foreground = null;
            btn.FontWeight = FontWeight.Normal;
        }
    }
    public class RelayCommand : ICommand
    {
        private readonly Action<object?> _execute;
        private readonly Func<object?, bool>? _canExecute;

        public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
        {
            _execute = execute;
            _canExecute = canExecute;
        }

        public event EventHandler? CanExecuteChanged;
        public bool CanExecute(object? parameter) => _canExecute == null || _canExecute(parameter);
        public void Execute(object? parameter) => _execute(parameter);
    }
}
