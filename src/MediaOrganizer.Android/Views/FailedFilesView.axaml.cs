using Avalonia.Controls;
using Avalonia.Interactivity;
using MediaOrganizer.Shared.ViewModels;
using Button = Avalonia.Controls.Button;

namespace MediaOrganizer.Android.Views;

public partial class FailedFilesView : UserControl
{
    public FailedFilesView()
    {
        InitializeComponent();
    }

    
    private void OnOpenItem(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: FailedItem item } && DataContext is FailedFilesViewModel vm)
            vm.OpenWithSystemCommand.Execute(item);
    }
}
