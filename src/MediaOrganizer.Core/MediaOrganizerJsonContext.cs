using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using MediaOrganizer.Core.Configuration;
using MediaOrganizer.Core.Storage;

namespace MediaOrganizer.Core;





[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(AppConfig))]
[JsonSerializable(typeof(PatternsFile))]
[JsonSerializable(typeof(ShareQrPayload))]
internal sealed partial class MediaOrganizerJsonContext : JsonSerializerContext;


public static class AppJson
{
    
    
    
    private static readonly JsonSerializerOptions Options = new(MediaOrganizerJsonContext.Default.Options)
    {
        RespectNullableAnnotations = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static JsonTypeInfo<AppConfig> AppConfig { get; } = (JsonTypeInfo<AppConfig>)Options.GetTypeInfo(typeof(AppConfig));
    public static JsonTypeInfo<PatternsFile> PatternsFile { get; } = (JsonTypeInfo<PatternsFile>)Options.GetTypeInfo(typeof(PatternsFile));

    
    public static JsonTypeInfo<ShareQrPayload> ShareQrPayload { get; } = (JsonTypeInfo<ShareQrPayload>)Options.GetTypeInfo(typeof(ShareQrPayload));
}
