using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaOrganizer.Core;
using MediaOrganizer.Core.Analysis;
using MediaOrganizer.Core.Configuration;
using MediaOrganizer.Core.Models;
using MediaOrganizer.Core.Patterns;
using MediaOrganizer.Shared.ViewModels;
using System.Collections.ObjectModel;

namespace MediaOrganizer.Desktop.ViewModels;

public sealed record RegexTestItem(string Sample, bool Matched, string Result);


public partial class MagicToolsViewModel : ViewModelBase
{
    private readonly List<PatternDefinition> _patterns;
    private readonly AppState _state;
    
    private AnalysisResult? _lastResult;

    public ObservableCollection<string> Samples { get; } = [];
    public ObservableCollection<RegexTestItem> TestResults { get; } = [];

    
    public ObservableCollection<MarkableCharVM> CharCells { get; } = [];

    
    public int[] TimestampLengthOptions { get; } = [10, 13, 16];

    [ObservableProperty]
    private string _sampleInfo = "尚未载入样本";

    [ObservableProperty]
    private string _selectedSample = "";

    [ObservableProperty]
    private string _fingerprint = "";

    [ObservableProperty]
    private string _regexText = "";

    [ObservableProperty]
    private string _patternName = "";

    [ObservableProperty]
    private string _saveHint = "";

    [ObservableProperty]
    private MarkableCharVM? _selectedChar;

    
    [ObservableProperty]
    private int _timestampLength = 13;

    
    [ObservableProperty]
    private MarkRole? _currentRole;

    
    [ObservableProperty]
    private string _regexInfo = "";

    public MagicToolsViewModel(AppState state)
    {
        _state = state;
        _patterns = state.Patterns;
    }

    

    public void LoadSamples(IEnumerable<string> names)
    {
        Samples.Clear();
        foreach (var n in names) Samples.Add(n);
        SampleInfo = $"{Samples.Count} 个样本";
        SelectedSample = Samples.FirstOrDefault() ?? "";
        if (!string.IsNullOrEmpty(SelectedSample)) TestRegex();
    }

    
    
    [RelayCommand]
    private void LoadFromSourceDir()
    {
        const int Max = 100;
        var dir = _state.Config.Paths.SourceDir;
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
        {
            SaveHint = "请先在设置/工作台指定源目录";
            return;
        }
        var names = Directory.EnumerateFiles(dir)
            .Take(Max)
            .Select(Path.GetFileName)
            .Where(n => n is not null)
            .Select(n => n!)
            .ToArray();
        LoadSamples(names);
        SaveHint = $"已从源目录载入 {names.Length} 个文件名样本";
    }

    
    public void LoadFromAnalysisResult(AnalysisResult? result, int max = 100)
    {
        _lastResult = result;
        if (result is null)
        {
            SaveHint = "尚无分析结果，请先在工作台完成一次分析";
            return;
        }
        var names = result.Parsed.Select(p => p.File.FileName)
            .Concat(result.Unparsed.Select(u => u.File.FileName))
            .Take(max)
            .ToArray();
        LoadSamples(names);
        SaveHint = $"已从分析结果载入 {names.Length} 个文件名样本";
    }

    
    
    [RelayCommand]
    private void LoadFromFailedFiles()
    {
        var result = _lastResult;
        if (result is null)
        {
            SaveHint = "尚无分析结果，请先在工作台完成一次分析";
            return;
        }

        var names = result.Unparsed.Select(u => u.File.FileName).Take(100).ToArray();
        if (names.Length == 0)
        {
            SaveHint = "分析结果中没有失败文件";
            return;
        }

        LoadSamples(names);
        SaveHint = $"已从失败文件载入 {names.Length} 个文件名样本";
    }

    
    [RelayCommand]
    private async Task BrowseJsonFile()
    {
        var top = App.MainWindow;
        if (top is null) return;

        var options = new FilePickerOpenOptions
        {
            Title = "选择 JSON 文件",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("JSON 文件") { Patterns = ["*.json"] },
                new FilePickerFileType("所有文件") { Patterns = ["*"] }
            ]
        };

        var files = await top.StorageProvider.OpenFilePickerAsync(options);
        var file = files.FirstOrDefault();
        if (file is null) return;

        try
        {
            var names = await LoadFileNamesFromJsonAsync(file.Path.LocalPath);
            if (names.Length == 0)
            {
                SaveHint = "JSON 文件中未找到有效的媒体文件名";
                return;
            }
            LoadSamples(names);
            SaveHint = $"已从 JSON 载入 {names.Length} 个文件名样本";
        }
        catch (Exception ex)
        {
            SaveHint = $"加载 JSON 失败：{ex.Message}";
        }
    }

    private static async Task<string[]> LoadFileNamesFromJsonAsync(string path)
    {
        var mediaExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".tiff", ".bmp", ".gif", ".webp",
            ".mp4", ".mov", ".avi", ".mkv", ".wmv", ".flv", ".webm",
            ".heic", ".heif"
        };

        bool IsMediaFile(string? name) => name is not null && mediaExts.Contains(Path.GetExtension(name));

        
        string json;
        try { json = await File.ReadAllTextAsync(path); }
        catch { return []; }
        try
        {
            var doc = System.Text.Json.JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Array)
            {
                return doc.RootElement.EnumerateArray()
                    .Select(e => e.GetString())
                    .Where(IsMediaFile)
                    .Select(s => Path.GetFileName(s!)!)
                    .Distinct()
                    .OrderBy(n => n)
                    .ToArray();
            }
        }
        
        catch {  }

        return [];
    }

    

    partial void OnSelectedSampleChanged(string value)
    {
        
        var nameWithoutExt = Path.GetFileNameWithoutExtension(value);
        Fingerprint = string.IsNullOrEmpty(value) ? "" : StructureFingerprint.Compute(nameWithoutExt);
        RebuildCharCells(value);
        TestRegex();
    }

    partial void OnSelectedCharChanged(MarkableCharVM? value)
    {
        foreach (var c in CharCells) c.IsSelected = ReferenceEquals(c, value);
    }

    
    [RelayCommand]
    private void SetRole(string roleName)
    {
        var role = roleName switch
        {
            "年" => MarkRole.Year,
            "月" => MarkRole.Month,
            "日" => MarkRole.Day,
            "时" => MarkRole.Hour,
            "分" => MarkRole.Minute,
            "秒" => MarkRole.Second,
            "时间戳" => MarkRole.Timestamp,
            "忽略" => MarkRole.Ignore,
            "必现" => MarkRole.Required,
            _ => MarkRole.None
        };

        
        if (role == MarkRole.Timestamp && SelectedChar is not null)
        {
            AutoRangeTimestamp(SelectedChar);
            return;
        }

        
        if (CurrentRole == role)
        {
            CurrentRole = null;
            SaveHint = $"已退出「{roleName}」标记模式";
            return;
        }

        CurrentRole = role;
        SaveHint = role == MarkRole.Timestamp
            ? $"已进入「时间戳」标记模式，点击数字起始位置将自动选中 {TimestampLength} 位"
            : $"已进入「{roleName}」标记模式，点击字符标记（可连续点击多个字符扩展范围），再次点击「{roleName}」退出";
    }

    
    private void AutoRangeTimestamp(MarkableCharVM cell)
    {
        var start = CharCells.IndexOf(cell);
        if (start < 0) return;

        if (!char.IsDigit(cell.Char))
        {
            SaveHint = "时间戳必须从数字开始";
            return;
        }

        var end = start;
        while (end < CharCells.Count && char.IsDigit(CharCells[end].Char) && end - start < TimestampLength)
            end++;

        if (end - start != TimestampLength)
        {
            SaveHint = $"从位置 {start} 开始找不到 {TimestampLength} 位连续数字";
            return;
        }

        for (var i = start; i < end; i++) CharCells[i].Role = MarkRole.Timestamp;
        CurrentRole = null;
        SaveHint = $"已标记 {TimestampLength} 位时间戳（位置 {start}-{end - 1}）；点「从标记生成正则」生成规则";
    }

    private void RebuildCharCells(string fileName)
    {
        CharCells.Clear();
        
        var nameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
        foreach (var cell in PatternInferrer.ToCharCells(nameWithoutExt))
            CharCells.Add(new MarkableCharVM(cell.Char, cell.Role));
        SelectedChar = null;
        CurrentRole = null;
    }

    
    [RelayCommand]
    private void SelectChar(MarkableCharVM cell)
    {
        var index = CharCells.IndexOf(cell);
        if (index < 0) return;

        SelectedChar = cell;

        
        if (CurrentRole is null) return;

        
        if (CurrentRole == MarkRole.Timestamp)
        {
            AutoRangeTimestamp(cell);
            return;
        }

        var role = CurrentRole.Value;

        
        if (cell.Role != MarkRole.None && cell.Role != role)
        {
            SaveHint = $"位置 {index} 已标记为「{cell.Role.Label()}」，请先清除标记";
            return;
        }

        
        cell.Role = role;

        
        var min = CharCells.Select((c, i) => (c, i)).Where(x => x.c.Role == role).Min(x => x.i);
        var max = CharCells.Select((c, i) => (c, i)).Where(x => x.c.Role == role).Max(x => x.i);
        for (var i = min; i <= max; i++)
        {
            if (CharCells[i].Role == MarkRole.None)
                CharCells[i].Role = role;
        }

        SaveHint = $"已标记「{role.Label()}」（位置 {min}-{max}）；继续点击扩展，或选下一个角色";
    }

    [RelayCommand]
    private void ClearMarks()
    {
        foreach (var cell in CharCells) cell.ResetRole();
        CurrentRole = null;
        SaveHint = "已清除全部标记";
    }

    [RelayCommand]
    private void GenerateFromMarks()
    {
        if (string.IsNullOrEmpty(SelectedSample)) { SaveHint = "请先选择样本"; return; }
        var pattern = PatternInferrer.GenerateFromMarks(SelectedSample, CharCells.Select(c => c.AsCell()).ToArray());
        if (pattern is null) { SaveHint = "请先圈选日期片段并标记"; return; }

        RegexText = pattern.Pattern;
        SaveHint = $"已生成正则：{pattern.Pattern}（映射 {string.Join(", ", pattern.GroupMapping.Select(kv => $"{kv.Key}→组{kv.Value}"))}）";
        TestRegex();
    }

    [RelayCommand]
    private void GenerateVariants()
    {
        if (Samples.Count == 0) { SaveHint = "请先载入样本"; return; }
        
        var nameOnlySamples = Samples.Select(s => Path.GetFileNameWithoutExtension(s) ?? s).ToArray();
        RegexText = PatternInferrer.GenerateVariantRegex(nameOnlySamples);
        SaveHint = $"已按 {Samples.Count} 个样本生成多变体正则；点「测试」验证覆盖";
        TestRegex();
    }

    

    private CancellationTokenSource? _testDebounceCts;

    partial void OnRegexTextChanged(string value)
    {
        
        _testDebounceCts?.Cancel();
        _testDebounceCts = new CancellationTokenSource();
        var token = _testDebounceCts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(150, token);
                await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(TestRegex);
            }
            catch (OperationCanceledException) { }
        });
    }

    [RelayCommand]
    private void TestRegex()
    {
        TestResults.Clear();
        SaveHint = "";
        if (string.IsNullOrWhiteSpace(RegexText) || Samples.Count == 0)
        {
            RegexInfo = string.IsNullOrWhiteSpace(RegexText) ? "" : $"模式   {RegexText}\n映射   -\n解析   无样本";
            return;
        }

        
        var nameOnlySamples = Samples.Select(s => Path.GetFileNameWithoutExtension(s) ?? s).ToArray();

        var pattern = PatternInferrer.Infer(RegexText, nameOnlySamples);
        if (pattern is null)
        {
            SaveHint = "正则无效：请先通过测试";
            RegexInfo = $"模式   {RegexText}\n映射   -\n解析   正则语法错误";
            return;
        }

        foreach (var sample in Samples)
        {
            var nameWithoutExt = Path.GetFileNameWithoutExtension(sample);
            
            var date = PatternEngine.TryExtract(nameWithoutExt, pattern, cache: false);
            TestResults.Add(new RegexTestItem(sample, date is not null,
                date is { } d ? d.ToString("yyyy-MM-dd HH:mm:ss") : "未命中"));
        }
        SaveHint = TestResults.Any(t => t.Matched) ? "测试通过，可保存" : "";

        
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"模式   {pattern.Pattern}");
        if (pattern.TimestampLength is { } len)
            sb.AppendLine($"映射   timestamp → 组 {pattern.GroupMapping["timestamp"]} · {len} 位");
        else
            sb.AppendLine($"映射   {string.Join(" / ", pattern.GroupMapping.Select(kv => $"{kv.Key}→组{kv.Value}"))}");
        var hit = TestResults.FirstOrDefault(t => t.Matched);
        sb.Append(hit is null ? "解析   无命中样本" : $"解析   {hit.Sample} → {hit.Result}");
        RegexInfo = sb.ToString();
    }

    

    [RelayCommand]
    private void SavePattern()
    {
        if (string.IsNullOrWhiteSpace(PatternName))
        {
            SaveHint = "请先填写规则名称";
            return;
        }
        if (string.IsNullOrWhiteSpace(RegexText))
        {
            SaveHint = "请先生成正则表达式";
            return;
        }
        if (TestResults.All(t => !t.Matched))
        {
            SaveHint = "没有样本命中，请调整正则后再保存";
            return;
        }

        var nameOnlySamples = Samples.Select(s => Path.GetFileNameWithoutExtension(s) ?? s).ToArray();
        var test = PatternInferrer.Infer(RegexText, nameOnlySamples)
                   ?? new PatternDefinition { Pattern = RegexText };
        var existing = _patterns.FirstOrDefault(p => p.Name == PatternName);
        if (existing is not null) _patterns.Remove(existing);

        _patterns.Add(new PatternDefinition
        {
            Name = PatternName,
            Pattern = RegexText,
            GroupMapping = test.GroupMapping,
            IgnoredGroups = test.IgnoredGroups,
            TimestampLength = test.TimestampLength,
            Enabled = true,
            Weight = 1.0,
            Builtin = false
        });
        _state.CommitPatterns();
        SaveHint = $"已保存「{PatternName}」到 patterns.json";
    }
}


public partial class MarkableCharVM : ObservableObject
{
    public MarkableCharVM(char ch, MarkRole role)
    {
        Char = ch;
        _role = role;
    }

    public char Char { get; }

    [ObservableProperty]
    private MarkRole _role;

    [ObservableProperty]
    private bool _isSelected;

    public string Brush => Role switch
    {
        MarkRole.Year => "#C42B1C",
        MarkRole.Month => "#C42B1C",
        MarkRole.Day => "#C42B1C",
        MarkRole.Hour => "#CA5010",
        MarkRole.Minute => "#CA5010",
        MarkRole.Second => "#CA5010",
        MarkRole.Timestamp => "#17A2B8",
        MarkRole.Ignore => "#808080",
        MarkRole.Required => "#FFD700",
        _ => char.IsDigit(Char) ? "#E91E8C" : char.IsLetter(Char) ? "#107C10" : "#0067C0"
    };

    public string Tooltip => Role == MarkRole.None ? Char.ToString() : $"{Char} → {Role.Label()}";

    partial void OnRoleChanged(MarkRole value)
    {
        OnPropertyChanged(nameof(Brush));
        OnPropertyChanged(nameof(Tooltip)); 
    }

    public void ResetRole() => Role = MarkRole.None;

    public CharCell AsCell() => new(Char, Role);
}
