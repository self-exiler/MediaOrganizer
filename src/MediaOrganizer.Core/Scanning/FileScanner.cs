using MediaOrganizer.Core.Models;
using MediaOrganizer.Core.Sources;

namespace MediaOrganizer.Core.Scanning;


public sealed class FileScanner : IFileScanner
{
    private readonly HashSet<string> _formats;
    private readonly bool _scanAllFiles;

    public FileScanner(IEnumerable<string> supportedFormats, bool scanAllFiles = false)
    {
        
        _formats = supportedFormats
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Select(f => "." + f.TrimStart('.'))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        _scanAllFiles = scanAllFiles;
    }

    public static FileScanner FromConfig(Configuration.AppConfig config)
        => new(config.Scan.SupportedFormats, config.Scan.ScanAllFiles);

    public IReadOnlyList<MediaFile> Scan(string sourceDir, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(sourceDir) || !Directory.Exists(sourceDir))
            return [];

        var list = new List<MediaFile>();
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            
            
            AttributesToSkip = FileAttributes.ReparsePoint
        };

        var dirInfo = new DirectoryInfo(sourceDir);
        foreach (var fi in dirInfo.EnumerateFiles("*", options))
        {
            ct.ThrowIfCancellationRequested();
            var ext = fi.Extension;
            if (!_scanAllFiles && _formats.Count > 0 && !_formats.Contains(ext)) continue;
            try
            {
                
                list.Add(new MediaFile(fi.FullName, fi.Length, ext.TrimStart('.'))
                {
                    Source = new LocalMediaSource(fi.FullName, fi.LastWriteTimeUtc, fi.Length)
                });
            }
            catch (Exception ex)
            {
                
                System.Diagnostics.Debug.WriteLine($"[FileScanner] Skipped file {fi.FullName}: {ex.Message}");
            }
        }
        return list;
    }
}
