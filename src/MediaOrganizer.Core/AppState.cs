using MediaOrganizer.Core.Configuration;

namespace MediaOrganizer.Core;






public sealed class AppState
{
    private readonly string _configPath;
    private readonly string _patternsPath;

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

    
    
    
    
    public void SaveConfig(bool notifyChanged = true)
    {
        JsonFileStore.Save(_configPath, Config, AppJson.AppConfig);
        if (notifyChanged) NotifyChainChanged();
    }

    public void SavePatterns()
    {
        PatternsStore.Save(_patternsPath, Patterns);
        NotifyChainChanged();
    }

    public void SaveAll()
    {
        SaveConfig(notifyChanged: false);
        SavePatterns();
    }

    
    public void NotifyChanged() => Changed?.Invoke();

    
    public void NotifyChainChanged()
    {
        Changed?.Invoke();
        ChainChanged?.Invoke();
    }
}
