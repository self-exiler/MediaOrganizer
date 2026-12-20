using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using MediaOrganizer.Core.Configuration;

namespace MediaOrganizer.Desktop.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        PropertyChanged += OnWindowPropertyChanged;
        UpdateMaximizeButtonState();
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

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == WindowStateProperty)
            UpdateMaximizeButtonState();
    }

    private void UpdateMaximizeButtonState()
    {
        var maximized = WindowState == WindowState.Maximized;
        MaximizeIcon.IsVisible = !maximized;
        RestoreIcon.IsVisible = maximized;
        MaximizeButton.IsVisible = CanMaximize;
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void OnMaximizeClick(object? sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
