using Avalonia.Controls;
using MediaOrganizer.Core.Configuration;

namespace MediaOrganizer.Desktop.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    
    public void ApplyWindowSize(AppConfig config)
    {
        if (string.IsNullOrWhiteSpace(config.General.WindowSize)) return;
        var parts = config.General.WindowSize.Split('x', 'X');
        if (parts.Length == 2
            && double.TryParse(parts[0], out var w) && w > 0
            && double.TryParse(parts[1], out var h) && h > 0)
        {
            Width = w;
            Height = h;
        }
    }
}
