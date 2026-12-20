using MediaOrganizer.Core.Configuration;

namespace MediaOrganizer.Core;

public enum AppStateChange
{
    None,
    Changed,
    ChainChanged
}

public sealed class AppState
{
    private static readonly TimeSpan ConfigSaveDelay = TimeSpan.FromMilliseconds(300);
    private readonly string _configPath;
    private readonly string _patternsPath;
    private readonly object _configSaveLock = new();
    private CancellationTokenSource? _configSaveCts;
    private Action<Exception?>? _configSaveCompleted;

    public AppState(AppConfig config, List<PatternDefinition> patterns, string configPath, string patternsPath)
    {
        Config = config;
        Patterns = patterns;
        _configPath = configPath;
        _patternsPath = patternsPath;
    }

    public AppConfig Config { get; }
    public List<PatternDefinition> Patterns { get; }

    public event Action? Changed;
    public event Action? ChainChanged;

    public string? LoadError { get; private init; }
    public string? QuarantinedConfigPath { get; private init; }
    public string? QuarantinedPatternsPath { get; private init; }

    public static AppState Load(string configPath, string patternsPath)
    {
        string? configError = null;
        var config = JsonFileStore.Load(configPath, AppJson.AppConfig, e => configError = e);

        string? quarantined = null;
        if (config is null && configError is not null && File.Exists(configPath))
            quarantined = JsonFileStore.QuarantineCorrupt(configPath);

        string? patternsError = null;
        var patterns = PatternsStore.Load(patternsPath, e => patternsError = e);

        string? quarantinedPatterns = null;
        if (patternsError is not null && File.Exists(patternsPath))
            quarantinedPatterns = JsonFileStore.QuarantineCorrupt(patternsPath);

        var error = (configError, patternsError) switch
        {
            (null, null) => null,
            (not null, null) => configError,
            (null, not null) => patternsError,
            _ => $"{configError}；{patternsError}"
        };

        return new AppState(config ?? new AppConfig(), patterns, configPath, patternsPath)
        {
            LoadError = error,
            QuarantinedConfigPath = quarantined,
            QuarantinedPatternsPath = quarantinedPatterns
        };
    }

    public void CommitConfig(AppStateChange change = AppStateChange.ChainChanged)
    {
        var completed = CancelPendingConfigSave();
        try
        {
            JsonFileStore.Save(_configPath, Config, AppJson.AppConfig);
            Notify(change);
            CompleteCallback(completed, null);
        }
        catch (Exception ex)
        {
            CompleteCallback(completed, ex);
            throw;
        }
    }

    public void CommitPatterns()
    {
        PatternsStore.Save(_patternsPath, Patterns);
        Notify(AppStateChange.ChainChanged);
    }

    public void CommitAll()
    {
        var completed = CancelPendingConfigSave();
        try
        {
            JsonFileStore.Save(_configPath, Config, AppJson.AppConfig);
            PatternsStore.Save(_patternsPath, Patterns);
            Notify(AppStateChange.ChainChanged);
            CompleteCallback(completed, null);
        }
        catch (Exception ex)
        {
            CompleteCallback(completed, ex);
            throw;
        }
    }

    public void ScheduleConfigSave(Action<Exception?>? completed = null, bool invalidateChain = false)
    {
        if (invalidateChain) NotifyChainChanged();

        CancellationTokenSource pending;
        lock (_configSaveLock)
        {
            _configSaveCts?.Cancel();
            pending = new CancellationTokenSource();
            _configSaveCts = pending;
            _configSaveCompleted = completed;
        }

        _ = SaveScheduledConfigAsync(pending);
    }

    public void FlushPendingConfigSave()
    {
        Action<Exception?>? completed;
        CancellationTokenSource? pending;
        lock (_configSaveLock)
        {
            pending = _configSaveCts;
            if (pending is null) return;
            _configSaveCts = null;
            completed = _configSaveCompleted;
            _configSaveCompleted = null;
        }

        pending.Cancel();
        SaveConfigAndComplete(completed);
    }

    private async Task SaveScheduledConfigAsync(CancellationTokenSource pending)
    {
        try
        {
            await Task.Delay(ConfigSaveDelay, pending.Token);
        }
        catch (OperationCanceledException)
        {
            pending.Dispose();
            return;
        }

        Action<Exception?>? completed;
        lock (_configSaveLock)
        {
            if (!ReferenceEquals(_configSaveCts, pending))
            {
                pending.Dispose();
                return;
            }
            _configSaveCts = null;
            completed = _configSaveCompleted;
            _configSaveCompleted = null;
        }

        pending.Dispose();
        SaveConfigAndComplete(completed);
    }

    private void SaveConfigAndComplete(Action<Exception?>? completed)
    {
        Exception? error = null;
        try
        {
            JsonFileStore.Save(_configPath, Config, AppJson.AppConfig);
        }
        catch (Exception ex)
        {
            error = ex;
        }
        CompleteCallback(completed, error);
    }

    private static void CompleteCallback(Action<Exception?>? completed, Exception? error)
    {
        if (completed is null) return;
        try
        {
            completed(error);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[AppState] Config save callback failed: {ex.Message}");
        }
    }

    private Action<Exception?>? CancelPendingConfigSave()
    {
        lock (_configSaveLock)
        {
            var pending = _configSaveCts;
            if (pending is null) return null;
            _configSaveCts = null;
            pending.Cancel();
            var completed = _configSaveCompleted;
            _configSaveCompleted = null;
            return completed;
        }
    }

    private void Notify(AppStateChange change)
    {
        switch (change)
        {
            case AppStateChange.Changed:
                NotifyChanged();
                break;
            case AppStateChange.ChainChanged:
                NotifyChainChanged();
                break;
        }
    }

    public void SaveConfig(bool notifyChanged = true)
        => CommitConfig(notifyChanged ? AppStateChange.ChainChanged : AppStateChange.None);

    public void SavePatterns() => CommitPatterns();
    public void SaveAll() => CommitAll();

    public void NotifyChanged() => Changed?.Invoke();

    public void NotifyChainChanged()
    {
        Changed?.Invoke();
        ChainChanged?.Invoke();
    }
}
