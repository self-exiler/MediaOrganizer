using MediaOrganizer.Core.Extraction;
using MediaOrganizer.Core.Platforms;

using ExifInterface = Android.Media.ExifInterface;

namespace MediaOrganizer.Android.Platforms;






public sealed class AndroidExifReader : IExifReader
{
    
    private static readonly string[] DateTags =
    [
        ExifInterface.TagDatetimeOriginal,
        ExifInterface.TagDatetimeDigitized,
        ExifInterface.TagDatetime
    ];

    public DateTimeOffset? ReadImageExif(Stream stream)
    {
        try
        {
            using var exif = new ExifInterface(stream);
            foreach (var tag in DateTags)
            {
                var value = exif.GetAttribute(tag);
                if (!string.IsNullOrEmpty(value) && ExifDateParser.TryParse(value, out var dt))
                    return new DateTimeOffset(dt, TimeZoneInfo.Local.GetUtcOffset(dt));
            }
        }
        catch
        {
            
        }
        return null;
    }
}
