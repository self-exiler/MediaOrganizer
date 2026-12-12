using Avalonia.Media.Imaging;

namespace MediaOrganizer.Shared.Services;





public interface IImageLoader
{
    Bitmap? LoadThumbnail(string identifier, int maxSize);
}
