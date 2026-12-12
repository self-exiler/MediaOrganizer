using System.Collections.Concurrent;
using MediaOrganizer.Core.Configuration;
using MediaOrganizer.Core.Platforms;
using MediaOrganizer.Core.Planning;
using MediaOrganizer.Core.Storage;
using MediaOrganizer.Core.Sources;

namespace MediaOrganizer.Core.Execution;

public sealed record FileOperationResult(
    int Succeeded, int Skipped, int Overwritten, int Renamed, int Failed,
    IReadOnlyList<string> Errors,
    
    IReadOnlyList<string>? SucceededPaths = null);







public sealed class FileOperator
{
    public const int MaxRetries = 3;
    private static readonly TimeSpan[] Backoff = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2)];

    private readonly IFileStorage _target;
    private readonly FileOperation _operation;
    private readonly ExistAction _existAction;
    private readonly bool _fixMtime;
    private readonly int _maxDegreeOfParallelism;

    public FileOperator(IFileStorage target, FileOperation operation, ExistAction existAction, bool fixMtime, int maxDegreeOfParallelism = 2)
    {
        _target = target;
        _operation = operation;
        _existAction = existAction;
        _fixMtime = fixMtime;
        _maxDegreeOfParallelism = maxDegreeOfParallelism <= 0 ? 2 : maxDegreeOfParallelism;
    }

    public async Task<FileOperationResult> ExecuteAsync(ArchivePlan plan, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        long ok = 0, skip = 0, overwrite = 0, rename = 0, fail = 0;
        var errors = new ConcurrentBag<string>();
        var succeededPaths = new ConcurrentBag<string>();
        var files = plan.Files;
        long processed = 0;

        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = _maxDegreeOfParallelism,
            CancellationToken = ct
        };

        if (_operation == FileOperation.Move && !_target.AllowsSourceDeletion)
            throw new InvalidOperationException("此目标只允许复制，不能删除源文件");

        
        
        var groups = files.ToLookup(f => f.RelativeTarget, StringComparer.OrdinalIgnoreCase);
        var protectedSources = _existAction == ExistAction.Overwrite && _target is LocalFileStorage
            ? files.Select(f => f.Source.Source).OfType<LocalMediaSource>()
                .Select(source => Path.GetFullPath(source.Identifier))
                .ToHashSet(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
            : null;

        await Parallel.ForEachAsync(groups, options, async (group, token) =>
        {
            var next = 1;
            foreach (var f in group)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    var target = f.RelativeTarget;
                    var exists = await ExistsWithRetryAsync(target, token);
                    if (exists && _existAction == ExistAction.Skip)
                    {
                        Interlocked.Increment(ref skip);
                    }
                    else
                    {
                        if (exists && _existAction == ExistAction.Rename)
                            (target, next) = await FindFreeNameAsync(target, next, groups, token);

                        
                        if (protectedSources is not null && _target is LocalFileStorage local
                            && protectedSources.Contains(local.Resolve(target)))
                            throw new IOException("归档目标也是本次计划中的源文件，已阻止覆盖");

                        await TransferWithRetryAsync(f, target, token);
                        if (_operation == FileOperation.Move)
                            f.Source.Source!.Delete();

                        if (exists && _existAction == ExistAction.Overwrite) Interlocked.Increment(ref overwrite);
                        if (exists && _existAction == ExistAction.Rename) Interlocked.Increment(ref rename);
                        succeededPaths.Add(f.Source.Path);
                        Interlocked.Increment(ref ok);
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    Interlocked.Increment(ref fail);
                    errors.Add($"{f.Source.FileName} -> {f.RelativeTarget}: {ex.Message}");
                }
                var done = Interlocked.Increment(ref processed);
                progress?.Report((double)done / files.Count);
            }
        });

        return new FileOperationResult((int)ok, (int)skip, (int)overwrite, (int)rename, (int)fail,
            errors.ToArray(), succeededPaths.ToArray());
    }

    private async Task<(string Path, int Next)> FindFreeNameAsync(
        string relativeTarget, int start, ILookup<string, PlannedFile> planned, CancellationToken ct)
    {
        var ext = Path.GetExtension(relativeTarget);
        var stem = relativeTarget[..^ext.Length];
        const int maxCandidates = 10_000;
        for (var i = start; i - start < maxCandidates; i++)
        {
            ct.ThrowIfCancellationRequested();
            var candidate = $"{stem}_{i}{ext}";
            if (!planned.Contains(candidate) && !await ExistsWithRetryAsync(candidate, ct))
                return (candidate, i + 1);
        }
        throw new IOException($"重名探测超过 {maxCandidates} 个候选仍无空位：{relativeTarget}");
    }

    private async Task TransferWithRetryAsync(PlannedFile f, string finalTarget, CancellationToken ct)
    {
        var source = f.Source.Source ?? throw new IOException("源对象缺少可读流，无法执行");
        var directory = PlanPath.Split(finalTarget).Dir;
        var temp = (directory.Length == 0 ? "" : directory + "/") + $"{Guid.NewGuid():N}.mo-tmp";
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await _target.CreateDirectoryAsync(directory, ct);
                try
                {
                    
                    
                    var expected = source.Length;
                    var actual = await _target.CopyFromAsync(source, temp, null, ct);
                    if (actual != expected)
                        throw new IOException($"大小校验失败：期望 {expected}，实际 {actual}");

                    
                    ct.ThrowIfCancellationRequested();
                    await _target.MoveAsync(temp, finalTarget, _existAction == ExistAction.Overwrite, ct);
                }
                catch
                {
                    
                    
                    await TryDeleteTempAsync(temp);
                    throw;
                }

                
                if (_fixMtime)
                {
                    try
                    {
                        await _target.SetModifiedUtcAsync(finalTarget, f.Date.UtcDateTime, ct);
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        PlatformServices.Current.Log($"[FileOperator] 时间戳设置失败（文件已归档成功）{finalTarget}：{ex.Message}");
                    }
                }
                return;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception) when (attempt < MaxRetries - 1)
            {
                await Task.Delay(Backoff[Math.Min(attempt, Backoff.Length - 1)], ct);
            }
        }
    }

    
    private async Task TryDeleteTempAsync(string temp)
    {
        try
        {
            await _target.DeleteAsync(temp, CancellationToken.None);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FileOperator] 清理临时文件失败 {temp}：{ex.Message}");
        }
    }

    
    private async Task<bool> ExistsWithRetryAsync(string relativeTarget, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await _target.ExistsAsync(relativeTarget, ct);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception) when (attempt < MaxRetries - 1)
            {
                await Task.Delay(Backoff[Math.Min(attempt, Backoff.Length - 1)], ct);
            }
        }
    }
}
