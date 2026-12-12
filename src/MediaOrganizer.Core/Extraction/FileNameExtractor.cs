using MediaOrganizer.Core.Models;
using MediaOrganizer.Core.Patterns;

namespace MediaOrganizer.Core.Extraction;


public sealed class FileNameExtractor(IReadOnlyList<Configuration.PatternDefinition> patterns, bool enabled, double weight) : IDateExtractor
{
    
    private readonly Configuration.PatternDefinition[] _sortedPatterns =
        patterns.Where(p => p.Enabled).OrderByDescending(p => p.Weight).ToArray();

    
    private readonly bool _hasTimestampPattern =
        patterns.Any(p => p.Enabled && p.TimestampLength is not null);

    public string Name => "FileName";
    public bool Enabled { get; } = enabled;
    public double Weight { get; } = weight;

    public DateTimeOffset? Extract(MediaFile file)
    {
        
        
        
        var name = Path.GetFileNameWithoutExtension(file.FileName);
        
        if (!PatternEngine.ContainsLikelyDate(name, _hasTimestampPattern))
            return null;
        foreach (var pattern in _sortedPatterns)
        {
            
            if (PatternEngine.TryExtract(name, pattern) is DateTimeOffset d) return d;
        }
        return null;
    }
}
