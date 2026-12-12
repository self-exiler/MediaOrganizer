using System.Text.Json.Serialization;

namespace MediaOrganizer.Core.Configuration;


public sealed class NetworkProfile
{
    public string Name { get; set; } = "";

    [JsonConverter(typeof(JsonStringEnumConverter<NetworkType>))]
    public NetworkType Type { get; set; } = NetworkType.Smb;

    
    public string Address { get; set; } = "";

    public string Username { get; set; } = "";

    
    public string Password { get; set; } = "";

    public DateTimeOffset? LastVerifiedAt { get; set; }
}


public sealed class ExtractorSetting
{
    public string Name { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public double Weight { get; set; } = 1.0;
}


public sealed class AppConfig : IJsonOnDeserialized
{
    public GeneralConfig General { get; set; } = new();
    public PathsConfig Paths { get; set; } = new();
    public ScanConfig Scan { get; set; } = new();
    public ExtractionConfig Extraction { get; set; } = new();
    public ExecuteConfig Execute { get; set; } = new();
    public List<NetworkProfile> NetworkProfiles { get; set; } = [];

    void IJsonOnDeserialized.OnDeserialized()
    {
        
        if (NetworkProfiles.Any(p => p is null || !Enum.IsDefined(p.Type))
            || Extraction.Extractors.Any(item => item is null) || Scan.SupportedFormats.Any(item => item is null)
            || !Enum.IsDefined(Execute.Operation) || !Enum.IsDefined(Execute.ExistAction)
            || !Enum.IsDefined(Execute.ClassificationLevel))
            throw new System.Text.Json.JsonException("配置含空条目或未知选项");
    }
}

public sealed class GeneralConfig
{
    public string Theme { get; set; } = "Default";
    public string WindowSize { get; set; } = "1280x760";
    public int PreviewSize { get; set; } = 320;
}

public sealed class PathsConfig
{
    public string SourceDir { get; set; } = "";
    public string OutputDir { get; set; } = "";

    
    public string OutputNetworkProfile { get; set; } = "";

    public string PendingDir { get; set; } = "";
}

public sealed class ScanConfig
{
    public List<string> SupportedFormats { get; set; } =
    [
        "jpg", "jpeg", "png", "tiff", "tif", "bmp", "webp", "heic", "heif",
        "mp4", "mov", "avi", "mkv", "wmv", "flv", "webm", "m4v", "mpg", "mpeg", "3gp", "3g2"
    ];

    
    public bool ScanAllFiles { get; set; }

    public int ProgressInterval { get; set; } = 10;

    
    public int MaxDegreeOfParallelism { get; set; }
}

public sealed class ExtractionConfig
{
    public int MaxYearsPast { get; set; } = 30;
    public int FutureDateBufferDays { get; set; }

    public List<ExtractorSetting> Extractors { get; set; } =
    [
        new() { Name = "Exif", Weight = 1.2 },
        new() { Name = "FileName", Weight = 1.1 },
        new() { Name = "FileSystem", Enabled = false, Weight = 0.8 }
    ];
}

public sealed class ExecuteConfig
{
    [JsonConverter(typeof(JsonStringEnumConverter<FileOperation>))]
    public FileOperation Operation { get; set; } = FileOperation.Copy;

    [JsonConverter(typeof(JsonStringEnumConverter<ExistAction>))]
    public ExistAction ExistAction { get; set; } = ExistAction.Skip;

    [JsonConverter(typeof(JsonStringEnumConverter<ClassificationLevel>))]
    public ClassificationLevel ClassificationLevel { get; set; } = ClassificationLevel.Day;

    public bool FixMtime { get; set; }

    
    public int MaxDegreeOfParallelism { get; set; }
}
