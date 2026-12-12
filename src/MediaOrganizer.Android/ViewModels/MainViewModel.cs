using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaOrganizer.Android.Platforms;
using MediaOrganizer.Shared.ViewModels;

namespace MediaOrganizer.Android.ViewModels;









public partial class MainViewModel : ViewModelBase
{
    public WorkbenchViewModel Workbench { get; }
    public FailedFilesViewModel FailedFiles { get; }
    public SettingsViewModel Settings { get; }
    public ReportViewModel Report { get; }

    private readonly WakeLockHolder _wakeLock;

    [ObservableProperty]
    private string _appTitle = "整理工作台";

    [ObservableProperty]
    private int _failedBadge;

    [ObservableProperty]
    private string _statusText = "就绪";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _drawerOpen;

    
    
    
    public string VersionText { get; } = BuildVersionText();

    private static string BuildVersionText()
    {
        string? version = null;
        try
        {
            var context = global::Android.App.Application.Context;
            version = context.PackageManager?
                .GetPackageInfo(context.PackageName!, 0)?
                .VersionName;
        }
        catch
        {
            
        }

        if (string.IsNullOrEmpty(version))
        {
            version = Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
                .InformationalVersion;
        }

        if (version is not null)
        {
            var plus = version.IndexOf('+'); 
            if (plus >= 0)
            {
                version = version[..plus];
            }
        }

        return $"v{version ?? "?"}-android · 开源 MIT";
    }

    [ObservableProperty]
    private int _selectedPage; 

    public MainViewModel(
        WorkbenchViewModel workbench,
        FailedFilesViewModel failedFiles,
        SettingsViewModel settings,
        ReportViewModel report,
        WakeLockHolder wakeLock)
    {
        Workbench = workbench;
        FailedFiles = failedFiles;
        FailedFiles.Items.CollectionChanged += (_, _) => FailedBadge = FailedFiles.Items.Count;
        Settings = settings;
        Report = report;
        _wakeLock = wakeLock;
    }

    partial void OnSelectedPageChanged(int value)
    {
        AppTitle = value switch
        {
            1 => "失败文件",
            2 => "分析报告",
            3 => "设置",
            _ => "整理工作台"
        };
        DrawerOpen = false; 
    }

    [RelayCommand]
    private void ToggleDrawer() => DrawerOpen = !DrawerOpen;

    [RelayCommand]
    private void CloseDrawer() => DrawerOpen = false;

    [RelayCommand]
    private void Navigate(int page)
    {
        SelectedPage = page;
        DrawerOpen = false;
    }

    partial void OnIsBusyChanged(bool value)
    {
        if (value) _wakeLock.Acquire();
        else _wakeLock.Release();
    }
}
