using System.Collections.Concurrent;
using System.Net;
using MediaOrganizer.Core.Sources;
using WebDAVClient;
using WebDAVClient.Helpers;

namespace MediaOrganizer.Core.Storage;


public sealed class WebDavFileStorage : IFileStorage
{
    private readonly IClient _client;
    private readonly string _basePath;
    
    
    private readonly ConcurrentDictionary<string, bool> _knownDirs = new();

    public WebDavFileStorage(string baseAddress, string username, string password)
    {
        
        var uri = new Uri(WebDavAddress.Sanitize(baseAddress));
        
        
        _client = new Client(new NetworkCredential(username, password));
        _client.Server = uri.GetLeftPart(UriPartial.Authority);
        _client.BasePath = uri.AbsolutePath.TrimEnd('/');
        _basePath = _client.BasePath;
    }

    
    public WebDavFileStorage(IClient client, string basePath)
    {
        _client = client;
        _basePath = basePath;
    }

    private string Resolve(string relativePath)
        => _basePath + "/" + relativePath.TrimStart('/'); 

    public async Task<bool> ExistsAsync(string relativePath, CancellationToken ct = default)
    {
        try
        {
            var item = await _client.GetFile(Resolve(relativePath), ct);
            return item is not null;
        }
        catch (WebDAVException ex) when (ex.GetHttpCode() == 404)
        {
            
            
            return false;
        }
    }

    
    private async Task<bool> ExistsForCreateAsync(string relativePath, CancellationToken ct)
    {
        try
        {
            return await ExistsAsync(relativePath, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            System.Diagnostics.Debug.WriteLine($"[WebDavFileStorage] 目录探测失败按不存在处理 {relativePath}：{ex.Message}");
            return false;
        }
    }

    public async Task CreateDirectoryAsync(string relativePath, CancellationToken ct = default)
    {
        
        var segments = relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var current = "";
        foreach (var seg in segments)
        {
            current = current.Length == 0 ? seg : current + "/" + seg;
            if (_knownDirs.ContainsKey(current)) continue;
            if (!await ExistsForCreateAsync(current + "/", ct))
            {
                try
                {
                    
                    if (!await _client.CreateDir(Resolve(PlanPath.Split(current).Dir), seg, ct)
                        && !await ExistsAsync(current + "/", ct))
                        throw new IOException($"WebDAV 创建目录失败：{current}");
                }
                catch (WebDAVConflictException)
                {
                    
                    if (!await ExistsAsync(current + "/", ct)) throw;
                }
            }
            _knownDirs[current] = true;
        }
    }

    
    
    
    private async Task<long> TryGetServerLengthAsync(string relativePath, CancellationToken ct)
    {
        try
        {
            var item = await _client.GetFile(Resolve(relativePath), ct);
            return item?.ContentLength ?? -1;
        }
        catch (WebDAVException ex) when (ex.GetHttpCode() == 404)
        {
            return -1;
        }
    }

    public async Task<long> CopyFromAsync(IMediaSource source, string relativeTarget, IProgress<long>? progress = null, CancellationToken ct = default)
    {
        
        var (parent, name) = PlanPath.Split(relativeTarget);
        await using var src = source.OpenRead();
        var ok = await _client.Upload(Resolve(parent), src, name, null, ct);
        if (!ok) throw new IOException($"WebDAV 上传失败：{relativeTarget}");
        progress?.Report(source.Length);
        
        var actual = await TryGetServerLengthAsync(relativeTarget, ct);
        if (actual < 0)
            throw new IOException($"WebDAV 上传后无法回查文件大小：{relativeTarget}");
        if (actual != source.Length)
            throw new IOException($"WebDAV 上传大小校验失败：期望 {source.Length}，实际 {actual}");
        return actual;
    }

    public Task DeleteAsync(string relativePath, CancellationToken ct = default)
        => _client.DeleteFile(Resolve(relativePath), null, ct);

    public async Task MoveAsync(string relativeFrom, string relativeTo, bool overwrite, CancellationToken ct = default)
    {
        if (!await _client.MoveFile(Resolve(relativeFrom), Resolve(relativeTo), overwrite, null, null, ct))
            throw new IOException($"WebDAV 提交失败：{relativeTo}");
    }

    public Task SetModifiedUtcAsync(string relativePath, DateTime utc, CancellationToken ct = default)
    {
        
        return Task.CompletedTask;
    }

    
    public void Dispose()
        => (_client as IDisposable)?.Dispose();
}
