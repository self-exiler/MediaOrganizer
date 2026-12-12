using MediaOrganizer.Core.Models;
using MediaOrganizer.Core.Scanning;

namespace MediaOrganizer.Android.Platforms;


public sealed class AndroidFileScanner(FileScanner pathScanner) : IFileScanner
{
    public IReadOnlyList<MediaFile> Scan(string sourceDir, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (string.IsNullOrEmpty(sourceDir)) return [];

        sourceDir = SafPaths.ResolveDirectory(sourceDir);
        if (!Directory.Exists(sourceDir))
            throw new IOException($"源目录不存在或无权访问：{sourceDir}（请检查「所有文件访问」权限）");
        return pathScanner.Scan(sourceDir, ct);
    }
}
