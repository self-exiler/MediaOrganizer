using MediaOrganizer.Core.Models;
using MediaOrganizer.Core.Platforms;

namespace MediaOrganizer.Core.Extraction;





public sealed class ExifExtractor(bool enabled, double weight, IExifReader? exifReader) : IDateExtractor
{
    public string Name => "Exif";
    public bool Enabled { get; } = enabled;
    public double Weight { get; } = weight;

    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mov", ".avi", ".mkv", ".wmv", ".flv", ".webm", ".m4v", ".mpg", ".mpeg", ".3gp", ".3g2"
    };

    public DateTimeOffset? Extract(MediaFile file)
    {
        var ext = Path.GetExtension(file.FileName);
        return VideoExtensions.Contains(ext)
            ? ExtractFromVideo(file)
            : ExtractFromImage(file);
    }

    private DateTimeOffset? ExtractFromImage(MediaFile file)
    {
        if (exifReader is null || file.Source is null) return null;
        try
        {
            using var stream = file.Source.OpenRead();
            return exifReader.ReadImageExif(stream);
        }
        catch (Exception ex)
        {
            
            System.Diagnostics.Debug.WriteLine($"[ExifExtractor] Image EXIF read failed for {file.FileName}: {ex.Message}");
            return null;
        }
    }

    
    private static readonly SemaphoreSlim VideoReadGate = new(2, 2);

    private static DateTimeOffset? ExtractFromVideo(MediaFile file)
    {
        if (file.Source is null) return null;
        VideoReadGate.Wait();
        try
        {
            var abstraction = new TagLibStreamFileAbstraction(file.FileName, file.Source.OpenRead);
            using var tagFile = TagLib.File.Create(abstraction);
            
            
            
            if (tagFile.Tag.DateTagged is { } d)
                return new DateTimeOffset(DateTime.SpecifyKind(d, DateTimeKind.Unspecified),
                    TimeZoneInfo.Local.GetUtcOffset(d));
        }
        catch (Exception ex)
        {
            
            System.Diagnostics.Debug.WriteLine($"[ExifExtractor] Video tag read failed for {file.FileName}: {ex.Message}");
        }
        finally
        {
            VideoReadGate.Release();
        }
        return null;
    }
}
