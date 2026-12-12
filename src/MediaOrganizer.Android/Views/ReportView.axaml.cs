using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MediaOrganizer.Shared.ViewModels;
using Button = Avalonia.Controls.Button;

namespace MediaOrganizer.Android.Views;

public partial class ReportView : UserControl
{
    public ReportView()
    {
        InitializeComponent();
    }

    
    private async void OnCopyReport(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button button || DataContext is not ReportViewModel { ReportText: { Length: > 0 } text }) return;
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null) return;

        try
        {
            
            
            await ClipboardExtensions.SetTextAsync(clipboard, text);
        }
        catch
        {
            
            return;
        }

        button.Content = "已复制";
        button.IsEnabled = false;
        var restore = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        restore.Tick += (_, _) =>
        {
            restore.Stop();
            button.Content = "复制文本";
            button.IsEnabled = true;
        };
        restore.Start();
    }
}
