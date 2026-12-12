using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Button = Avalonia.Controls.Button;
using MediaOrganizer.Android.Platforms;
using MediaOrganizer.Android.ViewModels;
using MediaOrganizer.Android.Views;
using MediaOrganizer.Core;
using MediaOrganizer.Core.Logging;
using MediaOrganizer.Core.Platforms;
using MediaOrganizer.Core.Scanning;
using MediaOrganizer.Core.Storage;
using MediaOrganizer.Shared.Services;
using MediaOrganizer.Shared.ViewModels;

namespace MediaOrganizer.Android;

public partial class App : Avalonia.Application
{
    private bool _initialized;

    
    public static MainViewModel? Main { get; private set; }

    
    public static IConfirmDialog? Confirm { get; private set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    
    

    
    
    
    
    
    public void InitializeApp(MainActivity activity)
    {
        if (_initialized) return;
        _initialized = true;

        var dataDir = activity.FilesDir?.AbsolutePath ?? Path.GetTempPath();
        Directory.CreateDirectory(dataDir);
        var configPath = Path.Combine(dataDir, "config.json");
        var patternsPath = Path.Combine(dataDir, "patterns.json");

        var state = AppState.Load(configPath, patternsPath);
        var logger = new AppLogger();
        
        if (state.LoadError is not null)
            logger.Warn($"配置文件加载异常，已回退默认值：{state.LoadError}");
        if (state.QuarantinedConfigPath is not null)
            logger.Warn($"损坏的配置文件已隔离至：{state.QuarantinedConfigPath}");
        if (state.QuarantinedPatternsPath is not null)
            logger.Warn($"损坏的模式文件已隔离至：{state.QuarantinedPatternsPath}");

        
        
        PlatformServices.Current = new PlatformServices
        {
            Credentials = new AndroidCredentialCrypto(),
            LogSink = logger.Info,
            EnsureNetworkAccessAsync = MainActivity.EnsureNetworkAccessAsync,
            CreateLocalStorage = path => new LocalFileStorage(SafPaths.ResolveDirectory(path))
        };

        var folderPicker = new SafFolderPicker();
        var fileSaver = new AndroidFileSaver();
        var confirm = new AndroidConfirmDialog();
        var opener = new AndroidSystemFileOpener();
        var wakeLock = new WakeLockHolder();
        Confirm = confirm;

        
        
        var jobHost = new OrganizeJobHost(confirm);
        OrganizeJobHost.Current = jobHost;

        var workbench = new WorkbenchViewModel(
            state, logger, folderPicker,
            () => CoreFactory.CreateAnalyzer(state.Config, state.Patterns,
                new AndroidFileScanner(FileScanner.FromConfig(state.Config)), new AndroidExifReader()),
            dataDir,
            jobHost);

        
        var failedFiles = new FailedFilesViewModel(state, logger, confirm, opener);
        
        var settings = new SettingsViewModel(state, ThemeHelper.Apply, new AndroidQrScanner());
        var report = new ReportViewModel(fileSaver);
        var main = new MainViewModel(workbench, failedFiles, settings, report, wakeLock);

        workbench.AnalysisChanged += result =>
        {
            failedFiles.Refresh(result);
            if (result is not null) report.Set(result, state.Config.Paths.OutputDir, workbench.LastReportText);
        };
        workbench.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(WorkbenchViewModel.IsBusy))
                main.IsBusy = workbench.IsBusy;
            if (e.PropertyName == nameof(WorkbenchViewModel.StatusText))
                main.StatusText = workbench.StatusText;
        };

        Main = main;

        
        ThemeHelper.Apply(state.Config.General.Theme);

        if (ApplicationLifetime is ISingleViewApplicationLifetime singleView)
            singleView.MainView = new MainView { DataContext = main };
    }
}





public class AppTheme : Styles
{
    public AppTheme()
    {
        Add(new Style(x => x.Is<Button>())
        {
            Setters =
            {
                new Setter(Button.MinHeightProperty, 44d),
                new Setter(Button.PaddingProperty, new Thickness(16, 10)),
                new Setter(Button.CornerRadiusProperty, new CornerRadius(8)),
                new Setter(Button.FontSizeProperty, 14d),
            }
        });
        Add(new Style(x => x.Is<TextBox>())
        {
            Setters =
            {
                new Setter(TextBox.MinHeightProperty, 44d),
                new Setter(TextBox.CornerRadiusProperty, new CornerRadius(8)),
                new Setter(TextBox.FontSizeProperty, 14d),
            }
        });
        
        Add(new Style(x => x.Is<ListBoxItem>())
        {
            Setters = { new Setter(ListBoxItem.MinHeightProperty, 48d) }
        });
    }
}
