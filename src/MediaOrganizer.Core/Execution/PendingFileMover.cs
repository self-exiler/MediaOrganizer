using MediaOrganizer.Core.Configuration;
using MediaOrganizer.Core.Models;
using MediaOrganizer.Core.Planning;
using MediaOrganizer.Core.Storage;

namespace MediaOrganizer.Core.Execution;

public sealed record PendingMoveResult(int Moved, int Failed, IReadOnlyList<string> MovedIdentifiers, IReadOnlyList<string> Errors);






public sealed class PendingFileMover
{
    
    public async Task<PendingMoveResult> MoveAsync(
        IReadOnlyList<MediaFile> files,
        IFileStorage target,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        
        var planned = files
            .Select(f => new PlannedFile(f, DateTimeOffset.Now,
                f.FileName.Replace('\\', '_').Replace('/', '_')))
            .ToArray();
        var result = new AnalysisResult("", DateTimeOffset.Now, [], []);
        var plan = new ArchivePlan(result, "", ClassificationLevel.Day, planned);

        var r = await new FileOperator(target, FileOperation.Move, ExistAction.Rename, fixMtime: false)
            .ExecuteAsync(plan, progress, ct);

        return new PendingMoveResult(r.Succeeded, r.Failed, r.SucceededPaths ?? [], r.Errors);
    }
}
