using Android.Content;
using Android.Graphics;
using MediaOrganizer.Shared.Services;

namespace MediaOrganizer.Android.Platforms;






public sealed class AndroidQrScanner : IQrScanner
{
    public async Task<string?> ScanAsync(QrScanSource source)
    {
        var activity = MainActivity.Instance;
        if (activity is null) return null;

        if (source == QrScanSource.Gallery)
        {
            var intent = new Intent(Intent.ActionGetContent);
            intent.SetType("image/*");
            intent.AddCategory(Intent.CategoryOpenable);
            var picked = await activity.StartForResultAsync(intent, RequestCodes.PickQrImage);
            if (picked?.Data is null) return null;
            
            return await Task.Run(() => DecodeGalleryImage(activity, picked.Data));
        }

        var result = await activity.StartForResultAsync(new Intent(activity, typeof(ScanActivity)), RequestCodes.ScanQr);
        return result?.GetStringExtra(ScanActivity.ExtraText);
    }

    
    
    private static string? DecodeGalleryImage(MainActivity activity, global::Android.Net.Uri uri)
    {
        Bitmap? bitmap = null;
        try
        {
            var bounds = new BitmapFactory.Options { InJustDecodeBounds = true };
            using (var s = activity.Resolver.OpenInputStream(uri))
                BitmapFactory.DecodeStream(s, null, bounds);
            if (bounds.OutWidth <= 0 || bounds.OutHeight <= 0) return null;

            var sample = 1;
            while (bounds.OutWidth / (sample * 2) >= 2048 || bounds.OutHeight / (sample * 2) >= 2048)
                sample *= 2;

            using var stream = activity.Resolver.OpenInputStream(uri);
            bitmap = BitmapFactory.DecodeStream(stream, null, new BitmapFactory.Options { InSampleSize = sample });
            if (bitmap is null) return null;
            return QrDecoder.DecodeBitmap(bitmap);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[AndroidQrScanner] gallery decode failed: {ex.Message}");
            return null;
        }
        finally
        {
            bitmap?.Recycle();
        }
    }
}
