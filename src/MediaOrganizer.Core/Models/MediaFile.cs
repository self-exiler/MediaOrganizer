using System.Text.Json.Serialization;
using MediaOrganizer.Core.Sources;

namespace MediaOrganizer.Core.Models;






public sealed record MediaFile(string Path, long Size, string Extension)
{
    
    [JsonIgnore]
    public IMediaSource? Source { get; init; }

    private string? _fileName;

    
    
    public string FileName => Source?.DisplayName ?? (_fileName ??= System.IO.Path.GetFileName(Path));
}


public sealed record ParsedFile(MediaFile File, DateTimeOffset Date, string Source);


public sealed record UnparsedFile(MediaFile File, string Reason);


public sealed record AnalysisResult(
    string SourceDir,
    DateTimeOffset AnalyzedAt,
    IReadOnlyList<ParsedFile> Parsed,
    IReadOnlyList<UnparsedFile> Unparsed)
{
    public int Total => Parsed.Count + Unparsed.Count;
    public double SuccessRate => Total == 0 ? 0 : (double)Parsed.Count / Total;
}
