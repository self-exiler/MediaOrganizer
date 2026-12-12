using MediaOrganizer.Core.Models;

namespace MediaOrganizer.Core.Scanning;





public interface IFileScanner
{
    
    IReadOnlyList<MediaFile> Scan(string sourceDir, CancellationToken ct = default);
}
