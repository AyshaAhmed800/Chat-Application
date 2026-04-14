using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using System;
namespace ChatApplication.Views;

public partial class ChatView : UserControl
{
    private readonly ChatViewModel viewModel = new();

    public ChatView()
    {
        InitializeComponent();
        DataContext = viewModel;

        viewModel.AutoStart();

        // Subscribe to property changes for CurrentMessages
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ChatViewModel.CurrentMessages))
            {
                // Scroll to end when messages change
                Dispatcher.UIThread.Post(() =>
                {
                    var scrollViewer = this.FindControl<ScrollViewer>("MessagesScrollViewer");
                    scrollViewer?.ScrollToEnd();
                });
            }
        };
    }

    private void Send_Click(object? sender, RoutedEventArgs e) => viewModel.SendMessage();

    private void MessageInput_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            viewModel.SendMessage();
            e.Handled = true;
        }
    }
}