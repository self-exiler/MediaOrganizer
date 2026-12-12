using Avalonia.Controls;
using Avalonia.Interactivity;
using MediaOrganizer.Android.Platforms;
using MediaOrganizer.Shared.ViewModels;
using Button = Avalonia.Controls.Button;

namespace MediaOrganizer.Android.Views;






public partial class SettingsView : UserControl
{
    private SettingsViewModel? _vm;

    public SettingsView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => _vm = DataContext as SettingsViewModel;
    }

    

    private void OnWeightDecrement(object? sender, RoutedEventArgs e) => AdjustWeight(sender, -0.1);

    private void OnWeightIncrement(object? sender, RoutedEventArgs e) => AdjustWeight(sender, +0.1);

    private static void AdjustWeight(object? sender, double delta)
    {
        if (sender is Button { DataContext: ExtractorSettingVM vm })
            vm.Weight = Math.Round(Math.Clamp(vm.Weight + delta, 0, 2), 1);
    }

    

    private void OnEditProfile(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: NetworkProfileVM vm } && _vm is { } s)
            s.BeginEditNetworkCommand.Execute(vm);
    }

    
    
    
    
    private async void OnMoreProfile(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: NetworkProfileVM vm } || _vm is null) return;

        try
        {
            string[] actions = ["编辑", "测试连接", "删除"];
            var picked = await AndroidOptionPicker.PickAsync(vm.Name, actions, -1);
            switch (picked)
            {
                case 0:
                    _vm.BeginEditNetworkCommand.Execute(vm);
                    break;
                case 1:
                    _vm.TestProfileCommand.Execute(vm);
                    break;
                case 2 when App.Confirm is { } confirm:
                    var confirmed = await confirm.ConfirmAsync(
                        "删除网络位置",
                        $"确定删除「{vm.Name}」吗？该操作不可恢复。");
                    if (confirmed)
                        _vm.DeleteNetworkCommand.Execute(vm);
                    break;
            }
        }
        catch
        {
            
        }
    }

    private void OnTestEditing(object? sender, RoutedEventArgs e)
        => _vm?.TestNetworkCommand.Execute(null);
}
