using System.Buffers;
using MediaOrganizer.Core.Sources;

namespace MediaOrganizer.Core.Storage;


public sealed class LocalFileStorage(string rootPath) : IFileStorage
{
    private readonly string Root = string.IsNullOrWhiteSpace(rootPath)
        ? throw new ArgumentException("rootPath cannot be null or empty.", nameof(rootPath))
        : Path.GetFullPath(rootPath);

    public bool AllowsSourceDeletion => true;

    internal string Resolve(string relativePath)
    {
        var rel = relativePath.Replace('/', Path.DirectorySeparatorChar);
        var full = Path.GetFullPath(Path.Combine(Root, rel));
        
        
        
        var relative = Path.GetRelativePath(Root, full);
        if (relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || Path.IsPathRooted(relative))
            throw new IOException($"目标路径越出输出根目录：{relativePath}");
        return full;
    }

    public Task<bool> ExistsAsync(string relativePath, CancellationToken ct = default)
        => Task.FromResult(File.Exists(Resolve(relativePath)));

    public Task CreateDirectoryAsync(string relativePath, CancellationToken ct = default)
    {
        Directory.CreateDirectory(Resolve(relativePath));
        return Task.CompletedTask;
    }

    public async Task<long> CopyFromAsync(IMediaSource source, string relativeTarget, IProgress<long>? progress = null, CancellationToken ct = default)
    {
        var target = Resolve(relativeTarget);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        await using var src = source.OpenRead();
        await using var dst = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20, useAsync: true);
        var buffer = ArrayPool<byte>.Shared.Rent(8 * 1024 * 1024);
        try
        {
            long copied = 0;
            int read;
            while ((read = await src.ReadAsync(buffer.AsMemory(), ct)) > 0)
            {
                ct.ThrowIfCancellationRequested();
                await dst.WriteAsync(buffer.AsMemory(0, read), ct);
                copied += read;
                progress?.Report(copied);
            }
            return copied;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    public Task DeleteAsync(string relativePath, CancellationToken ct = default)
    {
        var path = Resolve(relativePath);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    public Task MoveAsync(string relativeFrom, string relativeTo, bool overwrite, CancellationToken ct = default)
    {
        var from = Resolve(relativeFrom);
        var to = Resolve(relativeTo);
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        
        ct.ThrowIfCancellationRequested();
        File.Move(from, to, overwrite);
        return Task.CompletedTask;
    }

    public Task SetModifiedUtcAsync(string relativePath, DateTime utc, CancellationToken ct = default)
    {
        File.SetLastWriteTimeUtc(Resolve(relativePath), utc);
        return Task.CompletedTask;
    }

    
    public void Dispose()
    {
    }
}
