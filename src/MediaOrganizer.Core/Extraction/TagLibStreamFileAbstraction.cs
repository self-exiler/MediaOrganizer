namespace MediaOrganizer.Core.Extraction;






public sealed class TagLibStreamFileAbstraction(string name, Func<Stream> openRead) : TagLib.File.IFileAbstraction
{
    public string Name { get; } = name;

    public Stream ReadStream => EnsureSeekable(openRead());

    public Stream WriteStream => throw new NotSupportedException("只读场景不支持写入流");

    public void CloseStream(Stream stream) => stream.Close();

    
    public static Stream EnsureSeekable(Stream stream, int maxBufferedBytes = 32 * 1024 * 1024)
    {
        if (stream.CanSeek) return stream;
        var buffer = new MemoryStream();
        try
        {
            ArgumentOutOfRangeException.ThrowIfNegative(maxBufferedBytes);
            var chunk = new byte[64 * 1024];
            int count;
            while ((count = stream.Read(chunk, 0, chunk.Length)) > 0)
            {
                if (buffer.Length + count > maxBufferedBytes)
                    throw new IOException("视频元数据流超过内存缓冲上限");
                buffer.Write(chunk, 0, count);
            }
            buffer.Position = 0;
            return buffer;
        }
        catch
        {
            buffer.Dispose(); 
            throw;
        }
        finally
        {
            stream.Close();
        }
    }
}
