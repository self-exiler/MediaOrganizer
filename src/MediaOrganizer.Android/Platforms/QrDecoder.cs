using AndroidX.Camera.Core;
using ZXing;

namespace MediaOrganizer.Android.Platforms;







internal sealed class GrayLuminanceSource : LuminanceSource
{
    private readonly byte[] _luminance;

    internal GrayLuminanceSource(byte[] luminance, int width, int height) : base(width, height)
        => _luminance = luminance;

    public override byte[] Matrix => _luminance;

    public override byte[] getRow(int y, byte[] row)
    {
        var width = Width;
        if (row is null || row.Length < width)
            row = new byte[width];
        Array.Copy(_luminance, y * width, row, 0, width);
        return row;
    }

    
    
    public override LuminanceSource invert() => new InvertedLuminanceSource(this);
}





internal static class QrDecoder
{
    public static string? Decode(LuminanceSource source)
    {
        var reader = new ZXing.QrCode.QRCodeReader();
        
        
        
        var hints = new Dictionary<DecodeHintType, object>
        {
            [DecodeHintType.CHARACTER_SET] = "UTF-8",
            [DecodeHintType.POSSIBLE_FORMATS] = new List<BarcodeFormat> { BarcodeFormat.QR_CODE },
            [DecodeHintType.TRY_HARDER] = true,
        };
        
        for (var pass = 0; pass < 2; pass++)
        {
            var candidate = pass == 0 ? source : source.invert();
            BinaryBitmap bitmap;
            try
            {
                
                bitmap = new BinaryBitmap(new ZXing.Common.HybridBinarizer(candidate));
            }
            catch (Exception)
            {
                bitmap = new BinaryBitmap(new ZXing.Common.GlobalHistogramBinarizer(candidate));
            }
            try
            {
                return reader.decode(bitmap, hints)?.Text;
            }
            catch (ReaderException)
            {
                
            }
        }
        return null;
    }

    
    public static string? DecodeBitmap(global::Android.Graphics.Bitmap bitmap)
    {
        var width = bitmap.Width;
        var height = bitmap.Height;
        var pixels = new int[width * height];
        bitmap.GetPixels(pixels, 0, width, 0, 0, width, height);

        var luminance = new byte[pixels.Length];
        for (var i = 0; i < pixels.Length; i++)
        {
            var p = pixels[i];
            var r = (p >> 16) & 0xFF;
            var g = (p >> 8) & 0xFF;
            var b = p & 0xFF;
            luminance[i] = (byte)((r * 299 + g * 587 + b * 114) / 1000);
        }
        return Decode(new GrayLuminanceSource(luminance, width, height));
    }

    
    
    
    
    public static string? DecodeFrame(IImageProxy image)
    {
        var planes = image.GetPlanes()!;
        var plane = planes[0];
        var srcWidth = image.Width;
        var srcHeight = image.Height;
        var buffer = plane.Buffer!;
        var rowStride = plane.RowStride;
        var pixelStride = plane.PixelStride;

        var luminance = new byte[srcWidth * srcHeight];
        if (pixelStride == 1)
        {
            
            for (var row = 0; row < srcHeight; row++)
            {
                buffer.Position(row * rowStride);
                buffer.Get(luminance, row * srcWidth, srcWidth);
            }
        }
        else
        {
            
            for (var row = 0; row < srcHeight; row++)
            {
                var rowStart = row * rowStride;
                for (var col = 0; col < srcWidth; col++)
                {
                    var o = rowStart + col * pixelStride;
                    var r = buffer.Get(o) & 0xFF;
                    var g = buffer.Get(o + 1) & 0xFF;
                    var b = buffer.Get(o + 2) & 0xFF;
                    luminance[row * srcWidth + col] = (byte)((r * 299 + g * 587 + b * 114) / 1000);
                }
            }
        }
        buffer.Rewind();

        var (width, height, matrix) = image.ImageInfo!.RotationDegrees is 90 or 270
            ? Transpose(luminance, srcWidth, srcHeight)
            : (srcWidth, srcHeight, luminance);
        return Decode(new GrayLuminanceSource(matrix, width, height));
    }

    
    private static (int Width, int Height, byte[] Matrix) Transpose(byte[] luminance, int srcWidth, int srcHeight)
    {
        var rotated = new byte[luminance.Length];
        for (var y = 0; y < srcHeight; y++)
            for (var x = 0; x < srcWidth; x++)
                rotated[x * srcHeight + (srcHeight - 1 - y)] = luminance[y * srcWidth + x];
        return (srcHeight, srcWidth, rotated);
    }
}



internal sealed class QrFrameAnalyzer : Java.Lang.Object, ImageAnalysis.IAnalyzer
{
    private const string LogTag = "ScanQr";
    private readonly Action<string> _onResult;
    private long _done;
    private long _frameCount;

    public QrFrameAnalyzer(Action<string> onResult) => _onResult = onResult;

    public void Analyze(IImageProxy? image)
    {
        if (image is null) return;
        try
        {
            if (Interlocked.CompareExchange(ref _done, 1, 0) != 0) return;
            var n = Interlocked.Increment(ref _frameCount);

            
            if (n == 1)
            {
                var p = image.GetPlanes()![0];
                global::Android.Util.Log.Info(LogTag,
                    $"首帧：{image.Width}x{image.Height} format={image.Format} planes={image.GetPlanes()!.Length} " +
                    $"pixelStride={p.PixelStride} rowStride={p.RowStride} rotation={image.ImageInfo!.RotationDegrees}");
            }

            var text = QrDecoder.DecodeFrame(image);
            if (text is null)
            {
                
                if (n % 60 == 0)
                    global::Android.Util.Log.Info(LogTag, $"已解码 {n} 帧，尚未识别到二维码");
                Interlocked.Exchange(ref _done, 0);
                return;
            }
            global::Android.Util.Log.Info(LogTag, $"识别成功（第 {n} 帧）：{(text.Length > 40 ? text[..40] + "…" : text)}");
            _onResult(text);
        }
        catch (System.Exception ex)
        {
            
            global::Android.Util.Log.Warn(LogTag, "帧分析失败: " + ex.Message);
            Interlocked.Exchange(ref _done, 0);
        }
        finally
        {
            image.Close();
        }
    }
}
