using Avalonia.Controls;
using Avalonia.Interactivity;
using MediaOrganizer.Shared.ViewModels;

namespace MediaOrganizer.Android.Views;





public partial class WorkbenchView : UserControl
{
    public WorkbenchView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Subscribe();
        Loaded += (_, _) => Subscribe();
    }

    private WorkbenchViewModel? _vm;

    private void Subscribe()
    {
        if (ReferenceEquals(_vm, DataContext) || DataContext is not WorkbenchViewModel vm) return;
        if (_vm is not null) _vm.PropertyChanged -= OnVmPropertyChanged;
        _vm = vm;
        _vm.PropertyChanged += OnVmPropertyChanged;
        UpdateSteps();
    }

    private void OnVmPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(WorkbenchViewModel.IsBusy)
            or nameof(WorkbenchViewModel.HasResult)
            or nameof(WorkbenchViewModel.SourceDir))
            UpdateSteps();
    }

    
    private void UpdateSteps()
    {
        var vm = _vm;
        if (vm is null) return;

        var step1 = string.IsNullOrEmpty(vm.SourceDir) ? "cur" : "done";
        var step2 = vm.IsBusy ? "cur" : vm.HasResult ? "done" : "";
        var step3 = vm.HasResult && !vm.IsBusy ? "cur" : "";

        SetStep(Step1Circle, Step1Label, step1);
        SetStep(Step2Circle, Step2Label, step2);
        SetStep(Step3Circle, Step3Label, step3);
    }

    private static void SetStep(Border circle, TextBlock label, string state)
    {
        circle.Classes.Clear();
        label.Classes.Clear();
        circle.Classes.Add("stepCircle");
        label.Classes.Add("stepLabel");
        if (state.Length > 0)
        {
            circle.Classes.Add(state);
            label.Classes.Add(state);
        }
    }

    
    private void OnViewFailed(object? sender, RoutedEventArgs e)
        => App.Main?.NavigateCommand.Execute(1);
}
