using MediaOrganizer.Core.Sources;

namespace MediaOrganizer.Core.Storage;











public interface IFileStorage : IDisposable
{
    
    bool AllowsSourceDeletion => false;

    Task<bool> ExistsAsync(string relativePath, CancellationToken ct = default);

    
    Task CreateDirectoryAsync(string relativePath, CancellationToken ct = default);

    
    
    
    
    
    Task<long> CopyFromAsync(IMediaSource source, string relativeTarget, IProgress<long>? progress = null, CancellationToken ct = default);

    Task DeleteAsync(string relativePath, CancellationToken ct = default);

    
    Task MoveAsync(string relativeFrom, string relativeTo, bool overwrite, CancellationToken ct = default);

    
    Task SetModifiedUtcAsync(string relativePath, DateTime utc, CancellationToken ct = default);
}
