using MediaOrganizer.Core.Configuration;
using MediaOrganizer.Core.Models;

namespace MediaOrganizer.Core.Planning;


public sealed record PlannedFile(MediaFile Source, DateTimeOffset Date, string RelativeTarget);


public sealed record ArchivePlan(
    AnalysisResult Result,
    string OutputRoot,
    ClassificationLevel Level,
    IReadOnlyList<PlannedFile> Files);





public sealed class ArchivePlanner(ClassificationLevel level, int futureDateBufferDays = 0, DateTimeOffset? now = null)
{
    public ArchivePlan Plan(AnalysisResult result, string outputRoot)
    {
        var n = now ?? DateTimeOffset.Now;
        var files = new List<PlannedFile>(result.Parsed.Count);
        foreach (var parsed in result.Parsed)
        {
            var rel = BuildRelative(parsed.Date, n);
            
            files.Add(new PlannedFile(parsed.File, parsed.Date, $"{rel}/{parsed.File.FileName}"));
        }
        return new ArchivePlan(result, outputRoot, level, files);
    }

    private string BuildRelative(DateTimeOffset date, DateTimeOffset now)
    {
        
        var local = date.ToLocalTime();
        var sub = level switch
        {
            ClassificationLevel.Year => $"{local.Year:0000}",
            ClassificationLevel.Month => $"{local.Year:0000}/{local.Month:00}",
            _ => $"{local.Year:0000}/{local.Month:00}/{local.Day:00}"
        };
        
        return local.Date > now.Date.AddDays(futureDateBufferDays) ? $"FutureDate/{sub}" : sub;
    }
}
