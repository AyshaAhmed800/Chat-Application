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
            }
        });

        InitializeComponent();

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

    private void SelectInstanceA_Click(object? sender, RoutedEventArgs e)
    {
        var vm = ChatViewModel.Instance;
        if (vm == null) return;

        foreach (var inst in vm.Instances)
        {
            if (inst.Name == "InstanceA")
            {
                vm.SelectedInstance = inst;
                HighlightSelectedInstance("InstanceA");
                break;
            }
        }
    }

    private void SelectInstanceB_Click(object? sender, RoutedEventArgs e)
    {
        var vm = ChatViewModel.Instance;
        if (vm == null) return;

        foreach (var inst in vm.Instances)
        {
            if (inst.Name == "InstanceB")
            {
                vm.SelectedInstance = inst;
                HighlightSelectedInstance("InstanceB");
                break;
            }
        }
    }

    private void SelectInstanceC_Click(object? sender, RoutedEventArgs e)
    {
        var vm = ChatViewModel.Instance;
        if (vm == null) return;

        foreach (var inst in vm.Instances)
        {
            if (inst.Name == "InstanceC")
            {
                vm.SelectedInstance = inst;
                HighlightSelectedInstance("InstanceC");
                break;
            }
        }
    }

    private void SelectInstanceD_Click(object? sender, RoutedEventArgs e)
    {
        var vm = ChatViewModel.Instance;
        if (vm == null) return;

        foreach (var inst in vm.Instances)
        {
            if (inst.Name == "InstanceD")
            {
                vm.SelectedInstance = inst;
                HighlightSelectedInstance("InstanceD");
                break;
            }
        }
    }

    private void SelectInstanceE_Click(object? sender, RoutedEventArgs e)
    {
        var vm = ChatViewModel.Instance;
        if (vm == null) return;

        foreach (var inst in vm.Instances)
        {
            if (inst.Name == "InstanceE")
            {
                vm.SelectedInstance = inst;
                HighlightSelectedInstance("InstanceE");
                break;
            }
        }
    }
    private void HighlightSelectedInstance(string selectedInstanceName)
    {
        var buttons = new[] { InstanceAButton, InstanceBButton, InstanceCButton, InstanceDButton, InstanceEButton };
        var names = new[] { "InstanceA", "InstanceB", "InstanceC", "InstanceD", "InstanceE" };

        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] != null)
            {
                if (names[i] == selectedInstanceName)
                {
                    buttons[i].Background = new SolidColorBrush(Color.Parse("#F0F0F0"));
                    buttons[i].Foreground = new SolidColorBrush(Color.Parse("#080808"));
                    buttons[i].FontWeight = FontWeight.Bold;
                }
                else
                {
                    buttons[i].Background = new SolidColorBrush(Color.Parse("#CBCBCB")); 
                    buttons[i].Foreground = new SolidColorBrush(Color.Parse("#080808"));  
                    buttons[i].FontWeight = FontWeight.Normal;
                    buttons[i].IsVisible = true;
                }
            }
        }
    }
    private void NewInstance_Click(object? sender, RoutedEventArgs e)
    {
        var vm = ChatViewModel.Instance;
        if (vm == null) return;

        // Find next instance letter
        char nextLetter = 'F';
        var existingNames = vm.Instances.Select(i => i.Name).ToList();

        for (char c = 'F'; c <= 'Z'; c++)
        {
            if (!existingNames.Contains($"Instance{c}"))
            {
                nextLetter = c;
                break;
            }
        }

        // Create new instance
        var newInstance = new InstanceConfig
        {
            Name = $"Instance{nextLetter}",
            LocalIp = "127.0.0.1",
            LocalPort = (9000 + (nextLetter - 'A')).ToString(),
            RemoteIp = "127.0.0.1",
            RemotePort = (9001 + (nextLetter - 'A')).ToString()
        };

        vm.Instances.Add(newInstance);

        // Also save to config
        var config = new IniConfigService();
        var allInstances = vm.Instances.ToList();
        config.SaveInstances(allInstances);

        statusTextBlock.Text = $"Added {newInstance.Name}";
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
    private void GroupChat_Click(object? sender, RoutedEventArgs e)
    {
        var vm = ChatViewModel.Instance;
        if (vm == null) return;

        // Select all instances or send to all
        vm.SelectedInstance = null; // Indicates group chat
        statusTextBlock.Text = "Group Chat Mode - All Instances";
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