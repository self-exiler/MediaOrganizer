using ImageMagick;
using MediaOrganizer.Core.Platforms;
using MediaOrganizer.Core.Extraction;

namespace MediaOrganizer.Desktop.Services;





public sealed class MagickExifReader : IExifReader
{
    
    
    private static readonly ExifTag<string>[] DateTags =
        [ExifTag.DateTimeOriginal, ExifTag.DateTimeDigitized, ExifTag.DateTime];

    public DateTimeOffset? ReadImageExif(Stream stream)
    {
        try
        {
            using var image = new MagickImage();
            image.Ping(stream);
            var profile = image.GetExifProfile();
            if (profile is null) return null;

            
            foreach (var tag in DateTags)
            {
                var s = profile.GetValue(tag)?.Value ?? image.GetAttribute($"exif:{tag}");
                if (s is not null && ExifDateParser.TryParse(s, out var dt))
                    return new DateTimeOffset(dt, TimeZoneInfo.Local.GetUtcOffset(dt));
            }
        }
        catch (Exception ex)
        {
            
            System.Diagnostics.Debug.WriteLine($"[MagickExifReader] EXIF read failed: {ex.Message}");
        }
        return null;
    }
}
