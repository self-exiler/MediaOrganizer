using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaOrganizer.Core;
using MediaOrganizer.Core.Analysis;
using MediaOrganizer.Core.Configuration;
using MediaOrganizer.Core.Logging;
using MediaOrganizer.Core.Models;
using MediaOrganizer.Core.Planning;
using MediaOrganizer.Core.Platforms;
using MediaOrganizer.Shared.Services;

namespace MediaOrganizer.Shared.ViewModels;






public partial class WorkbenchViewModel : ViewModelBase
{
    private readonly AppConfig _config;
    private readonly AppLogger _logger;
    private readonly AppState _state;
    private readonly OrganizeSession _session;
    private readonly IFolderPicker _folderPicker;
    private readonly IJobHost? _jobHost;
    private CancellationTokenSource? _cts;
    
    private bool _suspendPersist;

    public event Action<AnalysisResult?>? AnalysisChanged;

    
    public string? LastReportText => _session.LastReportText;

    public string[] OperationOptions { get; } = ["复制 copy（保留原文件）", "移动 move"];
    public string[] ExistActionOptions { get; } = ["跳过 skip", "覆盖 overwrite", "重命名 rename（_1、_2…）"];
    public string[] LevelOptions { get; } = ["按日 2024/01/15", "按月 2024/01", "按年 2024"];

    
    
    
    
    
    public string[] OperationPickerOptions => IsLocalTarget ? OperationOptions : [OperationOptions[0]];

    [ObservableProperty]
    private string _sourceDir;

    [ObservableProperty]
    private string _outputDir;

    [ObservableProperty]
    private string _pendingDir;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private string _statusText = "就绪";

    [ObservableProperty]
    private int _totalFiles;

    
    
    public int ProgressMaximum => Math.Max(TotalFiles, 1);

    partial void OnTotalFilesChanged(int value)
        => OnPropertyChanged(nameof(ProgressMaximum));

    [ObservableProperty]
    private int _successFiles;

    [ObservableProperty]
    private int _failedFiles;

    [ObservableProperty]
    private string _successRate = "--";

    
    [ObservableProperty]
    private string _sourceSummary = "";

    [ObservableProperty]
    private bool _hasResult;

    [ObservableProperty]
    private bool _canExecute;

    [ObservableProperty]
    private string _planText = "请先完成分析";

    [ObservableProperty]
    private int _operationIndex;

    [ObservableProperty]
    private int _existActionIndex;

    [ObservableProperty]
    private int _levelIndex;

    [ObservableProperty]
    private bool _fixMtime;

    
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OperationPickerOptions))]
    private bool _isLocalTarget = true;

    [ObservableProperty]
    private int _outputTargetIndex;

    
    public string[] OutputTargetOptions { get; private set; } = ["本地目录"];

    public WorkbenchViewModel(
        AppState state,
        AppLogger logger,
        IFolderPicker folderPicker,
        Func<Analyzer> analyzerFactory,
        string dataDir,
        IJobHost? jobHost = null)
    {
        _state = state;
        _config = state.Config;
        _logger = logger;
        _folderPicker = folderPicker;
        _jobHost = jobHost;

        _sourceDir = _config.Paths.SourceDir;
        _outputDir = _config.Paths.OutputDir;
        _pendingDir = _config.Paths.PendingDir;
        _fixMtime = _config.Execute.FixMtime;
        _operationIndex = _config.Execute.Operation == FileOperation.Move ? 1 : 0;
        _existActionIndex = (int)_config.Execute.ExistAction;
        _levelIndex = (int)_config.Execute.ClassificationLevel;

        _session = new OrganizeSession(
            _config,
            analyzerFactory,
            dataDir,
            _config.Execute.ClassificationLevel,
            _config.Execute.Operation,
            _config.Execute.ExistAction,
            _config.Execute.FixMtime);
        _session.PlanChanged += OnPlanChanged;
        _state.Changed += ReloadPathsFromConfig;
        _state.ChainChanged += RebuildChain;
        ReloadPathsFromConfig();
    }

    private void ReloadOutputTargets()
    {
        var selected = _config.Paths.OutputNetworkProfile;
        var options = new List<string> { "本地目录" };
        options.AddRange(_config.NetworkProfiles.Select(p => $"网络位置：{p.Name}"));
        var index = 0;
        if (!string.IsNullOrEmpty(selected))
        {
            index = 1 + _config.NetworkProfiles.FindIndex(p => p.Name == selected);
            if (index == 0)
            {
                
                index = options.Count;
                options.Add($"已失效：{selected}");
            }
        }
        OutputTargetOptions = options.ToArray();
        OnPropertyChanged(nameof(OutputTargetOptions));
        OutputTargetIndex = index;
        UpdateNetworkState();
    }

    partial void OnOutputTargetIndexChanged(int value)
    {
        
        if (_suspendPersist || value < 0 || value > _config.NetworkProfiles.Count) return;
        _config.Paths.OutputNetworkProfile = value == 0 ? "" : _config.NetworkProfiles[value - 1].Name;
        if (OutputTargetOptions.Length > _config.NetworkProfiles.Count + 1)
            ReloadPathsFromConfig(); 
        else
            UpdateNetworkState();
        _state.CommitConfig(AppStateChange.None);
    }

    private void UpdateNetworkState()
    {
        IsLocalTarget = string.IsNullOrEmpty(_config.Paths.OutputNetworkProfile);
        if (!IsLocalTarget && OperationIndex == 1) OperationIndex = 0;
        RefreshPlanTarget();
    }

    private string DisplayTarget() => IsLocalTarget
        ? OutputDir : $"网络位置：{_config.Paths.OutputNetworkProfile}（仅复制）";

    private void RefreshPlanTarget()
    {
        if (_session.LastResult is { } result && _session.CurrentPlan?.OutputRoot != DisplayTarget())
            _session.SetResult(result, DisplayTarget());
    }

    private void OnPlanChanged(ArchivePlan plan)
    {
        if (_analysisGeneration != _generation) { CanExecute = false; return; }
        var op = _session.Operation == FileOperation.Move ? "移动" : "复制";
        PlanText = $"将对 {plan.Files.Count} 个文件执行「{op}」到 {plan.OutputRoot}";
        CanExecute = true;
    }

    
    private void OnAnalysisCompleted(AnalysisResult result)
    {
        if (_analysisGeneration != _generation) return;
        TotalFiles = result.Total;
        SuccessFiles = result.Parsed.Count;
        FailedFiles = result.Unparsed.Count;
        Progress = 100;
        SuccessRate = result.SuccessRate.ToString("P1");
        SourceSummary = string.Join(" · ", result.Parsed
            .GroupBy(p => p.Source)
            .OrderByDescending(g => g.Count())
            .Select(g => $"{g.Key} {g.Count():N0}"));
        StatusText = $"分析完成：{result.Total} 个文件，成功 {result.Parsed.Count}，失败 {result.Unparsed.Count}";
        _logger.Info(StatusText);
        HasResult = true;
        RefreshPlanTarget();
        AnalysisChanged?.Invoke(result);
    }

    [RelayCommand]
    private async Task BrowseSourceAsync()
    {
        if (await _folderPicker.PickFolderAsync() is { } dir) SourceDir = dir;
    }

    [RelayCommand]
    private async Task BrowseOutputAsync()
    {
        if (await _folderPicker.PickFolderAsync() is { } dir) OutputDir = dir;
    }

    [RelayCommand]
    private async Task BrowsePendingAsync()
    {
        if (await _folderPicker.PickFolderAsync() is { } dir) PendingDir = dir;
    }

    

    
    private void ReloadPathsFromConfig()
    {
        _suspendPersist = true;
        try
        {
            SourceDir = _config.Paths.SourceDir;
            OutputDir = _config.Paths.OutputDir;
            PendingDir = _config.Paths.PendingDir;
            ReloadOutputTargets();
        }
        finally
        {
            _suspendPersist = false;
        }
    }

    partial void OnOperationIndexChanged(int value)
        => _session.Operation = IsLocalTarget && value == 1 ? FileOperation.Move : FileOperation.Copy;

    partial void OnLevelIndexChanged(int value)
    {
        if (value >= 0 && value < LevelOptions.Length) _session.Level = (ClassificationLevel)value;
    }

    partial void OnSourceDirChanged(string value)
    {
        InvalidateAnalysis("源目录已变更，请重新分析后再执行");
        _config.Paths.SourceDir = value;
        if (!_suspendPersist) _state.CommitConfig(AppStateChange.None);
    }

    partial void OnOutputDirChanged(string value)
    {
        _config.Paths.OutputDir = value;
        if (!_suspendPersist) _state.CommitConfig(AppStateChange.None);
        
        if (!_suspendPersist) RefreshPlanTarget();
    }

    partial void OnPendingDirChanged(string value)
    {
        _config.Paths.PendingDir = value;
        if (!_suspendPersist) _state.CommitConfig(AppStateChange.None);
    }

    [RelayCommand]
    private async Task AnalyzeAsync()
    {
        if (IsBusy) return;

        _config.Paths.SourceDir = SourceDir;
        _config.Paths.OutputDir = OutputDir;
        IsBusy = true;
        try
        {
            _analysisGeneration = ++_generation;
            ClearAnalysis();
            PlanText = "正在分析…";
            Progress = 0;
            _logger.Info($"开始分析 {SourceDir}");
            var progress = CreateAnalysisProgress();
            var result = _jobHost is not null
                ? await _jobHost.AnalyzeAsync(_session, SourceDir, DisplayTarget(), progress)
                : await _session.AnalyzeAsync(SourceDir, DisplayTarget(), progress, StartLocalJob());
            OnAnalysisCompleted(result);
        }
        catch (OperationCanceledException)
        {
            StatusText = "分析已取消";
        }
        catch (Exception ex)
        {
            StatusText = $"分析失败：{ex.Message}";
            _logger.Error(StatusText);
        }
        finally
        {
            if (!HasResult && _analysisGeneration == _generation) PlanText = "请先完成分析";
            IsBusy = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    private CancellationToken StartLocalJob()
    {
        _cts = new CancellationTokenSource();
        return _cts.Token;
    }

    private Progress<AnalysisProgress> CreateAnalysisProgress()
    {
        var generation = _analysisGeneration;
        return new Progress<AnalysisProgress>(p =>
        {
            if (!IsBusy || HasResult || generation != _generation) return;
            TotalFiles = p.Total;
            SuccessFiles = p.Succeeded;
            FailedFiles = p.Failed;
            
            
            Progress = p.Total == 0 ? 0 : (double)p.Processed / p.Total * 100;
        });
    }

    [RelayCommand]
    private void CancelAnalysis()
    {
        _jobHost?.Cancel();
        _cts?.Cancel();
        StatusText = "正在取消…";
    }

    [RelayCommand]
    private async Task ExecuteFilesAsync()
    {
        
        if (IsBusy)
        {
            StatusText = "正在处理中，请稍候…";
            return;
        }

        if (!CanExecute || !_session.HasResult || _analysisGeneration != _generation)
        {
            StatusText = "尚无分析结果，请先执行分析";
            _logger.Warn("执行已拦截：尚无分析结果（可能是配置变更后计划已失效）");
            return;
        }

        
        
        if (IsLocalTarget && string.IsNullOrWhiteSpace(OutputDir))
        {
            StatusText = "请先选择输出目录，再执行归档";
            _logger.Warn($"执行已拦截：{StatusText}（输出目标=本地目录，OutputDir 为空）");
            return;
        }

        if (!IsLocalTarget)
        {
            var plan = _session.CurrentPlan;
            var profile = _config.NetworkProfiles.FirstOrDefault(p => p.Name == _config.Paths.OutputNetworkProfile);
            if (profile is null)
            {
                StatusText = "网络位置已失效，请重新选择输出目标";
                return;
            }

            try
            {
                if (!await PlatformServices.Current.EnsureNetworkAccessAsync(profile))
                {
                    StatusText = "未获局域网权限，请在系统设置中允许访问本地网络后重试";
                    return;
                }
            }
            catch (Exception ex)
            {
                StatusText = $"无法访问网络位置：{ex.Message}";
                return;
            }

            
            if (IsBusy || !CanExecute || !ReferenceEquals(plan, _session.CurrentPlan) || profile.Name != _config.Paths.OutputNetworkProfile
                || !_config.NetworkProfiles.Contains(profile))
            {
                StatusText = "任务或目标已变更，请确认计划后重新执行";
                return;
            }
        }

        
        _session.Operation = IsLocalTarget && OperationIndex == 1 ? FileOperation.Move : FileOperation.Copy;
        _session.ExistAction = (ExistAction)ExistActionIndex;
        _session.Level = (ClassificationLevel)LevelIndex;
        _session.FixMtime = FixMtime;

        _config.Execute.Operation = _session.Operation;
        _config.Execute.ExistAction = _session.ExistAction;
        _config.Execute.ClassificationLevel = _session.Level;
        _config.Execute.FixMtime = FixMtime;
        IsBusy = true;
        Progress = 0;

        try
        {
            _state.CommitConfig(AppStateChange.None);
            var progress = CreateExecuteProgress();
            var result = _jobHost is not null
                ? await _jobHost.ExecuteAsync(_session, progress)
                : await _session.ExecuteAsync(progress, StartLocalJob());

            StatusText = JobText.DescribeExecution(result);
            _logger.Info(StatusText);
            foreach (var err in result.Errors.Take(10))
                _logger.Warn(err);
        }
        catch (OperationCanceledException)
        {
            StatusText = "执行已取消";
        }
        catch (Exception ex)
        {
            StatusText = $"执行失败：{ex.Message}";
            _logger.Error(StatusText);
        }
        finally
        {
            IsBusy = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    private Progress<double> CreateExecuteProgress()
    {
        var lastFlush = DateTime.UtcNow;
        return new Progress<double>(p =>
        {
            
            if (p < 1.0 && (DateTime.UtcNow - lastFlush).TotalMilliseconds < 200)
                return;
            lastFlush = DateTime.UtcNow;
            Progress = p * 100;
        });
    }

    
    private int _generation;
    private int _analysisGeneration;

    
    private void RebuildChain()
    {
        _logger.Info("配置/规则已变更，提取链已重建");
        InvalidateAnalysis("提取配置已变更，请重新分析后再执行");
    }

    private void InvalidateAnalysis(string message)
    {
        _generation++;
        if (IsBusy)
        {
            
            _jobHost?.Cancel();
            _cts?.Cancel();
        }
        if (HasResult || IsBusy)
        {
            
            ClearAnalysis();
            PlanText = StatusText = message;
        }
    }

    private void ClearAnalysis()
    {
        _session.InvalidateResult();
        var hadResult = HasResult;
        HasResult = false;
        CanExecute = false;
        if (hadResult) AnalysisChanged?.Invoke(null);
    }
}
