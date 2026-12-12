using Avalonia.Media.Imaging;
using ImageMagick;

namespace MediaOrganizer.Desktop.Services;





public static class ThumbnailService
{
    public static Bitmap? Load(string path, int maxSize = 320)
    {
        byte[] png;
        try
        {
            using var image = new MagickImage(path);
            
            image.AutoOrient();
            if (image.Width > maxSize || image.Height > maxSize)
                image.Thumbnail(new MagickGeometry((uint)maxSize) { IgnoreAspectRatio = false });
            using var ms = new MemoryStream();
            image.Write(ms, MagickFormat.Png);
            png = ms.ToArray();
        }
        catch
        {
            return null; 
        }

        try
        {
            using var bmpStream = new MemoryStream(png);
            return new Bitmap(bmpStream);
        }
        catch
        {
            return null;
        }
    }
}
