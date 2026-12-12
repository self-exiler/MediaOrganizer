namespace MediaOrganizer.Core.Configuration;


public sealed class PatternDefinition
{
    public string Name { get; set; } = "";
    public string Pattern { get; set; } = "";

    
    public Dictionary<string, int> GroupMapping { get; set; } = new();

    
    public List<int> IgnoredGroups { get; set; } = [];

    
    public int? TimestampLength { get; set; }

    public bool Enabled { get; set; } = true;
    public double Weight { get; set; } = 1.0;
    public bool Builtin { get; set; }
}


public sealed class PatternsFile : System.Text.Json.Serialization.IJsonOnDeserialized
{
    public List<PatternDefinition> Patterns { get; set; } = [];

    void System.Text.Json.Serialization.IJsonOnDeserialized.OnDeserialized()
    {
        if (Patterns.Any(item => item is null)) throw new System.Text.Json.JsonException("文件名模式含空条目");
    }
}


public static class PatternsStore
{
    
    
    
    public static List<PatternDefinition> Load(string path, Action<string>? onError = null)
    {
        if (!File.Exists(path)) return GetBuiltinPatterns();
        var file = JsonFileStore.Load(path, AppJson.PatternsFile, onError);
        return file is null ? GetBuiltinPatterns() : file.Patterns;
    }

    public static void Save(string path, IReadOnlyList<PatternDefinition> patterns)
        => JsonFileStore.Save(path, new PatternsFile { Patterns = patterns.ToList() }, AppJson.PatternsFile);

    
    public static List<PatternDefinition> GetBuiltinPatterns() =>
    [
        new()
        {
            Name = "微信导出", Pattern = @"mm_export(\d{13})",
            GroupMapping = new() { ["timestamp"] = 1 }, TimestampLength = 13, Weight = 1.0, Builtin = true
        },
        new()
        {
            
            Name = "小红书", Pattern = @"(\d{4})(\d{2})(\d{2})[-_](\d{2})(\d{2})(\d{2})",
            GroupMapping = new() { ["year"] = 1, ["month"] = 2, ["day"] = 3, ["hour"] = 4, ["minute"] = 5, ["second"] = 6 },
            Weight = 0.9, Builtin = true
        },
        new()
        {
            Name = "通用日期时间", Pattern = @"(\d{4})[-_.](\d{1,2})[-_.](\d{1,2})[T _](\d{1,2})[-_.:](\d{2})[-_.:](\d{2})",
            GroupMapping = new() { ["year"] = 1, ["month"] = 2, ["day"] = 3, ["hour"] = 4, ["minute"] = 5, ["second"] = 6 },
            Weight = 1.0, Builtin = true
        },
        new()
        {
            Name = "通用日期", Pattern = @"(\d{4})[-_.](\d{1,2})[-_.](\d{1,2})",
            GroupMapping = new() { ["year"] = 1, ["month"] = 2, ["day"] = 3 },
            Weight = 0.9, Builtin = true
        },
        new()
        {
            
            Name = "紧凑日期时间", Pattern = @"(?<!\d)(\d{4})(\d{2})(\d{2})[ _]?(\d{2})(\d{2})(\d{2})(?!\d)",
            GroupMapping = new() { ["year"] = 1, ["month"] = 2, ["day"] = 3, ["hour"] = 4, ["minute"] = 5, ["second"] = 6 },
            Weight = 0.9, Builtin = true
        },
        new()
        {
            Name = "紧凑日期", Pattern = @"(?<!\d)(\d{4})(\d{2})(\d{2})(?!\d)",
            GroupMapping = new() { ["year"] = 1, ["month"] = 2, ["day"] = 3 },
            Weight = 0.8, Builtin = true
        },
        new()
        {
            Name = "秒级时间戳", Pattern = @"(^|[^0-9])(\d{10})([^0-9]|$)",
            GroupMapping = new() { ["timestamp"] = 2 }, TimestampLength = 10,
            Weight = 0.7, Builtin = true
        },
        new()
        {
            
            Name = "OPPO 相机", Pattern = @"IMG_(\d{4})(\d{2})(\d{2})_(\d{2})(\d{2})(\d{2})",
            GroupMapping = new() { ["year"] = 1, ["month"] = 2, ["day"] = 3, ["hour"] = 4, ["minute"] = 5, ["second"] = 6 },
            Weight = 0.8, Builtin = true
        },
        new()
        {
            Name = "毫秒级时间戳", Pattern = @"(^|[^0-9])(\d{13})([^0-9]|$)",
            GroupMapping = new() { ["timestamp"] = 2 }, TimestampLength = 13,
            Weight = 0.7, Builtin = true
        },
        new()
        {
            Name = "微秒级时间戳", Pattern = @"(^|[^0-9])(\d{16})([^0-9]|$)",
            GroupMapping = new() { ["timestamp"] = 2 }, TimestampLength = 16,
            Weight = 0.6, Builtin = true
        }
    ];
}
