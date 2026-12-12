using MediaOrganizer.Core.Models;

namespace MediaOrganizer.Core.Extraction;


public interface IDateExtractor
{
    string Name { get; }
    bool Enabled { get; }
    double Weight { get; }

    
    DateTimeOffset? Extract(MediaFile file);
}


public sealed record ExtractResult(DateTimeOffset Date, string Source);
