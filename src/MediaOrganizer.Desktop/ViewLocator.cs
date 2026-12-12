using Avalonia.Controls;
using Avalonia.Controls.Templates;
using MediaOrganizer.Desktop.ViewModels;
using MediaOrganizer.Desktop.Views;
using MediaOrganizer.Shared.ViewModels;

namespace MediaOrganizer.Desktop;





public sealed class ViewLocator : IDataTemplate
{
    private static readonly Dictionary<Type, Func<Control>> Views = new()
    {
        [typeof(WorkbenchViewModel)] = () => new WorkbenchView(),
        [typeof(FailedFilesViewModel)] = () => new FailedFilesView(),
        [typeof(MagicToolsViewModel)] = () => new MagicToolsView(),
        [typeof(ReportViewModel)] = () => new ReportView(),
        [typeof(SettingsViewModel)] = () => new SettingsView(),
        [typeof(LogsViewModel)] = () => new LogsView()
    };

    public Control? Build(object? param)
        => param is null
            ? null
            : Views.TryGetValue(param.GetType(), out var createView)
                ? createView()
                : new TextBlock { Text = "未找到视图：" + param.GetType().FullName };

    public bool Match(object? data) => data is ViewModelBase;
}
