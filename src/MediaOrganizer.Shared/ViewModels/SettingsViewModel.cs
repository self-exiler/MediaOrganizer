using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaOrganizer.Core;
using MediaOrganizer.Core.Configuration;
using MediaOrganizer.Core.Platforms;
using MediaOrganizer.Core.Security;
using MediaOrganizer.Core.Storage;
using MediaOrganizer.Shared.Services;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace MediaOrganizer.Shared.ViewModels;

public partial class ExtractorSettingVM : ObservableObject
{
    public required string Name { get; init; }

    
    public string DisplayLabel => Name switch
    {
        "Exif" => "EXIF 提取器",
        "FileName" => "文件名提取器",
        "FileSystem" => "文件系统提取器",
        _ => Name
    };

    [ObservableProperty]
    private bool _enabled;

    [ObservableProperty]
    private double _weight;
}


public sealed class NetworkProfileVM
{
    public required NetworkProfile Source { get; init; }
    public string Name => Source.Name;
    public string TypeLabel => Source.Type == NetworkType.Smb ? "SMB" : "WebDAV";
    public string Address => Source.Address;

    
    public string VerifiedLabel => (IsVerified ? "✓ " : "") + VerifiedTimeText;

    
    public bool IsVerified => Source.LastVerifiedAt is not null;

    public string VerifiedTimeText => Source.LastVerifiedAt is { } t ? $"{t:yyyy-MM-dd HH:mm}" : "未验证";
}


public partial class PatternSettingVM : ObservableObject
{
    private readonly PatternDefinition _source;

    public PatternSettingVM(PatternDefinition source)
    {
        _source = source;
        _enabled = source.Enabled;
    }

    public string Name => _source.Name;
    public string Regex => _source.Pattern;
    public double Weight => _source.Weight;
    public string Source => _source.Builtin ? "内置" : "自定义";

    
    public string IgnoredGroupsText => _source.IgnoredGroups.Count == 0
        ? "无"
        : string.Join(",", _source.IgnoredGroups);

    
    public string TimestampLengthText => _source.TimestampLength?.ToString() ?? "-";

    [ObservableProperty]
    private bool _enabled;

    partial void OnEnabledChanged(bool value)
    {
        _source.Enabled = value; 
    }
}





public partial class SettingsViewModel : ViewModelBase
{
    private readonly AppState _state;
    private readonly AppConfig _config;
    private readonly List<PatternDefinition> _patterns;
    private readonly Action<string>? _applyTheme;
    private readonly IQrScanner? _qrScanner;

    
    public event Action? NavigateToMagic;

    public ObservableCollection<ExtractorSettingVM> Extractors { get; } = [];
    public ObservableCollection<PatternSettingVM> Patterns { get; } = [];
    public ObservableCollection<NetworkProfileVM> NetworkProfiles { get; } = [];

    public string[] ThemeOptions { get; } = ["跟随系统", "浅色", "深色"];
    public string[] NetworkTypeOptions { get; } = ["SMB（\\\\服务器\\共享名）", "WebDAV（https://…）"];

    
    public sealed record IntOption(int Value, string Label)
    {
        public override string ToString() => Label;
    }

    public static IReadOnlyList<IntOption> MaxYearsOptions { get; } = [new(20, "20 年"), new(30, "30 年"), new(50, "50 年")];
    public static IReadOnlyList<IntOption> FutureBufferOptions { get; } =
        [new(0, "0 天（未来日期归入 FutureDate/）"), new(1, "1 天"), new(7, "7 天")];
    public static IReadOnlyList<IntOption> ScanParallelOptions { get; } =
        [new(0, "自动（CPU 核心数）"), new(1, "1（串行）"), new(2, "2"), new(4, "4"), new(8, "8")];
    public static IReadOnlyList<IntOption> ExecParallelOptions { get; } =
        [new(0, "自动（本地 2 / 网络 4）"), new(1, "1"), new(2, "2"), new(4, "4")];

    
    private NetworkProfile? _editingProfile; 

    
    private bool _loading;

    [ObservableProperty]
    private bool _editingNetwork;

    
    [ObservableProperty]
    private bool _hasQrScanner;

    [ObservableProperty]
    private string _editName = "";

    [ObservableProperty]
    private int _editTypeIndex;

    [ObservableProperty]
    private string _editAddress = "";

    [ObservableProperty]
    private string _editUsername = "";

    [ObservableProperty]
    private string _editPassword = "";

    [ObservableProperty]
    private string _networkHint = "";

    
    [ObservableProperty]
    private bool _isTestingNetwork;

    [ObservableProperty]
    private int _maxYearsPast;

    [ObservableProperty]
    private int _futureDateBufferDays;

    [ObservableProperty]
    private int _progressInterval;

    [ObservableProperty]
    private int _previewSize;

    [ObservableProperty]
    private int _themeIndex;

    [ObservableProperty]
    private string _windowSize = "";

    [ObservableProperty]
    private string _supportedFormatsText = "";

    [ObservableProperty]
    private bool _scanAllFiles;

    [ObservableProperty]
    private int _maxDegreeOfParallelism;

    [ObservableProperty]
    private int _executionParallelism;

    [ObservableProperty]
    private string _saveHint = "";

    [ObservableProperty]
    private string _patternSummary = "";

    public SettingsViewModel(AppState state, Action<string>? applyTheme = null, IQrScanner? qrScanner = null)
    {
        _state = state;
        _config = state.Config;
        _patterns = state.Patterns;
        _applyTheme = applyTheme;
        _qrScanner = qrScanner;
        HasQrScanner = qrScanner is not null;

        LoadFromConfig();

        RefreshExtractors();
        RefreshPatterns();
        RefreshNetworkProfiles();
    }

    private void LoadFromConfig()
    {
        
        _loading = true;
        try
        {
            MaxYearsPast = _config.Extraction.MaxYearsPast;
            FutureDateBufferDays = _config.Extraction.FutureDateBufferDays;
            ProgressInterval = _config.Scan.ProgressInterval;
            PreviewSize = _config.General.PreviewSize;
            ThemeIndex = ThemeIndexFromName(_config.General.Theme);
            WindowSize = _config.General.WindowSize;
            SupportedFormatsText = string.Join(", ", _config.Scan.SupportedFormats);
            ScanAllFiles = _config.Scan.ScanAllFiles;
            MaxDegreeOfParallelism = _config.Scan.MaxDegreeOfParallelism;
            ExecutionParallelism = _config.Execute.MaxDegreeOfParallelism;
        }
        finally { _loading = false; }
    }

    
    private void RefreshExtractors()
    {
        foreach (var vm in Extractors) vm.PropertyChanged -= OnExtractorChanged;
        Extractors.Clear();
        foreach (var s in _config.Extraction.Extractors)
        {
            var vm = new ExtractorSettingVM { Name = s.Name, Enabled = s.Enabled, Weight = s.Weight };
            vm.PropertyChanged += OnExtractorChanged;   
            Extractors.Add(vm);
        }
    }

    private void RefreshNetworkProfiles()
    {
        NetworkProfiles.Clear();
        foreach (var p in _config.NetworkProfiles)
            NetworkProfiles.Add(new NetworkProfileVM { Source = p });
    }

    

    [RelayCommand]
    private void Initialize()
    {
        _persistCts?.Cancel();
        _persistCts = null;
        ResetConfigToDefaults(_config);
        MergeBuiltinPatterns();
        LoadFromConfig();
        _applyTheme?.Invoke(_config.General.Theme);
        RefreshExtractors();
        _state.SaveAll();
        SaveHint = "已恢复默认配置与内置文件名模式";
    }

    private static void ResetConfigToDefaults(AppConfig config)
    {
        
        
        
        var defaults = new AppConfig();
        config.General = defaults.General;
        config.Paths = defaults.Paths;
        config.Scan = defaults.Scan;
        config.Extraction = defaults.Extraction;
        config.Execute = defaults.Execute;
    }

    

    [RelayCommand]
    private void BeginAddNetwork()
    {
        _editingProfile = null;
        EditName = "";
        EditTypeIndex = 0;
        EditAddress = "";
        EditUsername = "";
        EditPassword = "";
        NetworkHint = "支持 SMB 与 WebDAV。密码加密存储（Windows DPAPI / Android Keystore）。";
        EditingNetwork = true;
    }

    [RelayCommand]
    private void BeginEditNetwork(NetworkProfileVM vm)
    {
        _editingProfile = vm.Source;
        EditName = vm.Source.Name;
        EditTypeIndex = vm.Source.Type == NetworkType.Smb ? 0 : 1;
        EditAddress = vm.Source.Address;
        EditUsername = vm.Source.Username;
        EditPassword = "";
        NetworkHint = "密码留空则保留原密码；更换服务器或账号时请重新输入";
        EditingNetwork = true;
    }

    
    
    
    
    [RelayCommand]
    private async Task ScanImportAsync(QrScanSource source)
    {
        if (_qrScanner is null) return;

        string? raw;
        try
        {
            raw = await _qrScanner.ScanAsync(source);
        }
        catch (Exception ex)
        {
            NetworkHint = $"扫码失败：{ex.Message}";
            return;
        }
        if (raw is null) { NetworkHint = "已取消扫码"; return; }

        if (!ShareQr.TryParse(raw, out var payload, out var error))
        {
            NetworkHint = error ?? "二维码内容无效";
            return;
        }

        NetworkProfile profile;
        try
        {
            profile = ShareQr.ToNetworkProfile(payload);
        }
        catch (ArgumentException ex)
        {
            NetworkHint = ex.Message;
            return;
        }

        _editingProfile = null;
        EditName = UniqueNetworkName(profile.Name);
        EditTypeIndex = profile.Type == NetworkType.Smb ? 0 : 1;
        EditAddress = profile.Address;
        EditUsername = profile.Username;
        EditPassword = "";
        
        var hint = $"二维码不含密码，请输入 {profile.Username} 的密码并测试连接后保存";
        if (profile.Type == NetworkType.WebDav)
            hint += "；二维码地址为 http 方案，若服务器在 HTTPS 反代后请自行改为 https://";
        NetworkHint = hint;
        EditingNetwork = true;
    }

    
    private string UniqueNetworkName(string baseName)
    {
        var name = baseName;
        var i = 2;
        while (_config.NetworkProfiles.Any(p => p.Name == name))
            name = $"{baseName} {i++}";
        return name;
    }

    [RelayCommand]
    private void DeleteNetwork(NetworkProfileVM vm)
    {
        _config.NetworkProfiles.Remove(vm.Source);
        if (_config.Paths.OutputNetworkProfile == vm.Source.Name)
            _config.Paths.OutputNetworkProfile = "";
        RefreshNetworkProfiles();
        NetworkHint = $"已删除「{vm.Source.Name}」";
        _state.SaveConfig(notifyChanged: false);
        _state.NotifyChanged();
    }

    [RelayCommand]
    private async Task TestNetworkAsync()
    {
        var profile = BuildEditProfile();
        if (profile is null) return;
        var (ok, message) = await RunConnectionTestAsync(profile);
        NetworkHint = ok ? $"✓ {message}" : $"✗ {message}";
        if (ok && _editingProfile is { } saved && saved.Type == profile.Type
            && saved.Address == profile.Address && saved.Username == profile.Username && saved.Password == profile.Password)
        {
            saved.LastVerifiedAt = DateTimeOffset.Now;
            _state.SaveConfig(notifyChanged: false);
            RefreshNetworkProfiles();
        }
    }

    
    [RelayCommand]
    private async Task TestProfileAsync(NetworkProfileVM vm)
    {
        var (ok, message) = await RunConnectionTestAsync(vm.Source, $"「{vm.Name}」");
        NetworkHint = ok ? $"✓ 「{vm.Name}」{message}" : $"✗ 「{vm.Name}」{message}";
        if (ok)
        {
            vm.Source.LastVerifiedAt = DateTimeOffset.Now;
            _state.SaveConfig(notifyChanged: false);
            RefreshNetworkProfiles();
        }
    }

    
    
    
    
    private async Task<(bool Ok, string Message)> RunConnectionTestAsync(NetworkProfile profile, string label = "")
    {
        if (IsTestingNetwork) return (false, "正在测试其他连接，请稍候");
        IsTestingNetwork = true;
        NetworkHint = string.IsNullOrEmpty(label) ? "正在测试连接…" : $"正在测试{label}…";
        try
        {
            if (!await PlatformServices.Current.EnsureNetworkAccessAsync(profile))
                return (false, "未获局域网权限，请在系统设置中允许访问本地网络后重试");
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            return await Task.Run(() => StorageFactory.TestConnectionAsync(profile, cts.Token), cts.Token);
        }
        catch (OperationCanceledException)
        {
            return (false, "连接测试超时（30s）");
        }
        catch (Exception ex)
        {
            return (false, $"连接失败：{ex.Message}");
        }
        finally
        {
            IsTestingNetwork = false;
        }
    }

    [RelayCommand]
    private void SaveNetwork()
    {
        var profile = BuildEditProfile();
        if (profile is null) return;

        var existing = _config.NetworkProfiles.FirstOrDefault(p => p.Name == profile.Name);
        if (_editingProfile is null)
        {
            if (existing is not null) { NetworkHint = $"名称「{profile.Name}」已存在"; return; }
            _config.NetworkProfiles.Add(profile);
        }
        else
        {
            
            if (existing is not null && !ReferenceEquals(existing, _editingProfile))
            { NetworkHint = $"名称「{profile.Name}」已存在"; return; }
            
            var idx = _config.NetworkProfiles.IndexOf(_editingProfile);
            if (idx < 0) { NetworkHint = "原网络位置已删除，请重新添加"; return; }
            _config.NetworkProfiles[idx] = profile;
            
            
            if (_config.Paths.OutputNetworkProfile == _editingProfile.Name && profile.Name != _editingProfile.Name)
                _config.Paths.OutputNetworkProfile = profile.Name;
        }

        RefreshNetworkProfiles();
        EditingNetwork = false;
        EditPassword = "";
        _editingProfile = null;
        NetworkHint = $"已保存「{profile.Name}」；可在工作台选择该网络目标";
        _state.SaveConfig(notifyChanged: false);
        _state.NotifyChanged();
    }

    [RelayCommand]
    private void CancelNetwork()
    {
        EditingNetwork = false;
        EditPassword = "";
        _editingProfile = null;
        NetworkHint = "";
    }

    private NetworkProfile? BuildEditProfile()
    {
        if (string.IsNullOrWhiteSpace(EditName)) { NetworkHint = "请填写名称"; return null; }
        if (string.IsNullOrWhiteSpace(EditAddress)) { NetworkHint = @"请填写地址（SMB: \\server\share；WebDAV: https://…）"; return null; }
        if (string.IsNullOrWhiteSpace(EditPassword) && _editingProfile is null) { NetworkHint = "请填写密码"; return null; }

        var isNew = _editingProfile is null;

        
        
        
        var address = EditAddress.Trim();
        if (EditTypeIndex == 1)
        {
            try
            {
                var sanitized = WebDavAddress.Sanitize(address);
                if (sanitized != EditAddress) EditAddress = sanitized;
                address = sanitized;
            }
            catch (ArgumentException ex)
            {
                NetworkHint = ex.Message;
                return null;
            }
        }
        
        var type = EditTypeIndex == 0 ? NetworkType.Smb : NetworkType.WebDav;
        var keepOldPassword = !isNew && string.IsNullOrWhiteSpace(EditPassword);
        var sameEndpoint = _editingProfile is { } old && old.Type == type
            && old.Address == address && old.Username == EditUsername.Trim();
        if (keepOldPassword && !sameEndpoint && !string.IsNullOrEmpty(_editingProfile!.Password))
        {
            NetworkHint = "网络位置或账号已变更，请重新输入密码";
            return null;
        }
        string storedPassword;
        try
        {
            storedPassword = keepOldPassword
                ? _editingProfile!.Password ?? ""
                : CredentialCrypto.Encrypt(EditPassword);
        }
        catch (Exception ex)
        {
            
            NetworkHint = $"密码无法加密存储：{ex.Message}";
            return null;
        }

        return new NetworkProfile
        {
            Name = EditName.Trim(),
            Type = type,
            Address = address,
            Username = EditUsername.Trim(),
            Password = storedPassword,
            LastVerifiedAt = sameEndpoint && keepOldPassword ? _editingProfile?.LastVerifiedAt : null
        };
    }

    private void RefreshPatterns()
    {
        foreach (var previous in Patterns) previous.PropertyChanged -= OnPatternChanged;
        Patterns.Clear();
        foreach (var p in _patterns)
        {
            var vm = new PatternSettingVM(p);
            vm.PropertyChanged += OnPatternChanged;    
            Patterns.Add(vm);
        }
        PatternSummary = $"{_patterns.Count} 条 · {_patterns.Count(p => p.Enabled)} 启用";
    }

    private void OnPatternChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not PatternSettingVM vm) return;
        PatternSummary = $"{_patterns.Count} 条 · {_patterns.Count(p => p.Enabled)} 启用";
        
        _state.SavePatterns();
        SaveHint = $"「{vm.Name}」启用状态已保存";
    }

    [RelayCommand]
    private void DeletePattern(PatternSettingVM vm)
    {
        _patterns.RemoveAll(p => p.Name == vm.Name);
        RefreshPatterns();
        SaveHint = $"已删除「{vm.Name}」并保存";
        _state.SavePatterns();
    }

    [RelayCommand]
    private void RestoreDefaultPatterns()
    {
        MergeBuiltinPatterns();
        _state.SavePatterns();
        SaveHint = "已恢复全部内置模式并保存";
    }

    private void MergeBuiltinPatterns()
    {
        
        foreach (var builtin in PatternsStore.GetBuiltinPatterns())
        {
            var idx = _patterns.FindIndex(p => p.Name == builtin.Name);
            if (idx >= 0) _patterns[idx] = builtin;
            else _patterns.Add(builtin);
        }
        RefreshPatterns();
    }

    [RelayCommand]
    private void OpenMagicTools() => NavigateToMagic?.Invoke();

    private CancellationTokenSource? _persistCts;
    private string _pendingHint = "";

    
    private void Persist(string hint, bool invalidateAnalysis = false)
    {
        if (invalidateAnalysis) _state.NotifyChainChanged();
        _persistCts?.Cancel();
        _persistCts = new CancellationTokenSource();
        _pendingHint = hint;
        SaveHint = "正在保存设置…";
        _ = PersistAfterDelayAsync(_persistCts);
    }

    private async Task PersistAfterDelayAsync(CancellationTokenSource pending)
    {
        using (pending)
        {
            try { await Task.Delay(300, pending.Token); }
            catch (OperationCanceledException) { return; }
            if (ReferenceEquals(pending, _persistCts)) FlushPendingConfig();
        }
    }

    public void FlushPendingConfig()
    {
        if (_persistCts is null) return;
        _persistCts.Cancel();
        _persistCts = null;
        try
        {
            _state.SaveConfig(notifyChanged: false);
            SaveHint = _pendingHint;
        }
        catch (Exception ex)
        {
            SaveHint = $"设置保存失败：{ex.Message}";
        }
    }

    private void OnExtractorChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not ExtractorSettingVM vm) return;
        var setting = _config.Extraction.Extractors.FirstOrDefault(x => x.Name == vm.Name);
        if (setting is null) return;

        setting.Enabled = vm.Enabled;
        setting.Weight = vm.Weight;
        Persist($"「{vm.Name}」{Describe(e.PropertyName)}已保存", invalidateAnalysis: true);
    }

    private static string Describe(string? property)
        => property == nameof(ExtractorSettingVM.Weight) ? "权重" : "启用状态";

    

    partial void OnMaxYearsPastChanged(int value)
    {
        if (_loading) return;
        _config.Extraction.MaxYearsPast = value;
        Persist("最多追溯年限已保存", invalidateAnalysis: true);
    }

    partial void OnFutureDateBufferDaysChanged(int value)
    {
        if (_loading) return;
        _config.Extraction.FutureDateBufferDays = value;
        Persist("未来缓冲天数已保存", invalidateAnalysis: true);
    }

    partial void OnProgressIntervalChanged(int value)
    {
        if (_loading) return;
        _config.Scan.ProgressInterval = value;
        Persist("进度间隔已保存");
    }

    partial void OnMaxDegreeOfParallelismChanged(int value)
    {
        if (_loading) return;
        _config.Scan.MaxDegreeOfParallelism = value;
        Persist("扫描并发数已保存");
    }

    partial void OnExecutionParallelismChanged(int value)
    {
        if (_loading) return;
        _config.Execute.MaxDegreeOfParallelism = value;
        Persist("执行并发数已保存");
    }

    partial void OnScanAllFilesChanged(bool value)
    {
        if (_loading) return;
        _config.Scan.ScanAllFiles = value;
        Persist("扫描所有文件选项已保存", invalidateAnalysis: true);
    }

    partial void OnSupportedFormatsTextChanged(string value)
    {
        if (_loading) return;
        _config.Scan.SupportedFormats = value
            .Split(',', '，', ' ', ';')
            .Select(s => s.Trim().TrimStart('.'))
            .Where(s => s.Length > 0)
            .ToList();
        Persist("扩展名白名单已保存", invalidateAnalysis: true);
    }

    
    partial void OnThemeIndexChanged(int value)
    {
        if (_loading) return;
        var theme = ThemeNameFromIndex(value);
        _config.General.Theme = theme;
        _applyTheme?.Invoke(theme);
        Persist("主题已保存");
    }

    partial void OnWindowSizeChanged(string value)
    {
        if (_loading) return;
        _config.General.WindowSize = string.IsNullOrWhiteSpace(value) ? "1280x760" : value.Trim();
        Persist("窗口尺寸已保存");
    }

    partial void OnPreviewSizeChanged(int value)
    {
        if (_loading) return;
        _config.General.PreviewSize = value;
        Persist("预览图大小已保存");
    }

    private static readonly string[] ThemeNames = ["Default", "Light", "Dark"];

    private static string ThemeNameFromIndex(int index) => ThemeNames[Math.Clamp(index, 0, ThemeNames.Length - 1)];

    private static int ThemeIndexFromName(string name) => Math.Max(0, Array.IndexOf(ThemeNames, name));
}
