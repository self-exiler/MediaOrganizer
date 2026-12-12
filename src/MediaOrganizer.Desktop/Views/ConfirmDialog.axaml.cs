using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;

namespace MediaOrganizer.Desktop.Views;


public partial class ConfirmDialog : Window
{
    public ConfirmDialog()
    {
        InitializeComponent();
    }

    public ConfirmDialog(string title, string message) : this()
    {
        DataContext = new ConfirmViewModel(title, message);
    }

    private void OnConfirm(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        Close(true);
    }

    
    public static async Task<bool> AskAsync(Window owner, string title, string message)
    {
        var dlg = new ConfirmDialog(title, message)
        {
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        return await dlg.ShowDialog<bool>(owner);
    }
}

public sealed class ConfirmViewModel(string title, string message) : ObservableObject
{
    public string Title { get; } = title;
    public string Message { get; } = message;
}
