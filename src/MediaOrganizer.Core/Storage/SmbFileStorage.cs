using System.Collections.Concurrent;
using MediaOrganizer.Core.Sources;
using SMBLibrary;
using SMBLibrary.Client;
using FileAttributes = SMBLibrary.FileAttributes;

namespace MediaOrganizer.Core.Storage;











public sealed class SmbFileStorage : IFileStorage
{
    
    
    
    
    private const int MaxWriteChunkSize = 1024 * 1024;

    
    private const int FallbackWriteChunkSize = 64 * 1024;

    private readonly string _server;
    private readonly string _share;
    private readonly string _baseSmbPath; 
    private readonly string _username;
    private readonly string _password;

    private SMB2Client? _client;
    private ISMBFileStore? _store;
    private readonly SemaphoreSlim _gate = new(1, 1);

    
    private readonly ConcurrentDictionary<string, bool> _knownDirs = new();

    
    
    
    
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, bool>> _dirCache = new();

    public SmbFileStorage(string address, string username, string password)
    {
        var (server, share, path) = ParseAddress(address);
        _server = server;
        _share = share;
        _baseSmbPath = path;
        _username = username ?? "";
        _password = password ?? "";
    }

    
    public static (string Server, string Share, string Path) ParseAddress(string address)
    {
        var trimmed = address.Trim().TrimStart('\\', '/');
        var parts = trimmed.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
            throw new ArgumentException($"SMB 地址格式无效：{address}（应为 \\\\服务器\\共享名[\\路径]）");
        var path = string.Join('\\', parts[2..]);
        return (parts[0], parts[1], path);
    }

    private string ToSmbPath(string relativePath)
        => string.Join('\\', new[] { _baseSmbPath, relativePath.Replace('/', '\\') }.Where(s => !string.IsNullOrEmpty(s)));

    
    
    private string DirCacheKey(string relativeDirPath) => ToSmbPath(relativeDirPath);

    
    
    
    
    private int WriteChunkSize
    {
        get
        {
            var negotiated = (long)(_client?.MaxWriteSize ?? 0);
            var limit = negotiated > 0
                ? Math.Min(negotiated, MaxWriteChunkSize)
                : FallbackWriteChunkSize;
            return (int)Math.Clamp(limit, 4096, MaxWriteChunkSize);
        }
    }

    private void EnsureConnected()
    {
        if (_store is not null) return;

        var client = new SMB2Client();
        if (!client.Connect(_server, SMBTransportType.DirectTCPTransport))
            throw new IOException($"无法连接 SMB 服务器 {_server}:445（请检查地址与网络；若服务器强制 SMB 加密则不受支持）");
        try
        {
            var (domain, user) = SplitUser(_username);
            var loginStatus = client.Login(domain, user, _password);
            if (loginStatus != NTStatus.STATUS_SUCCESS)
                throw new IOException($"SMB 登录失败（{user}@{_server}）：{loginStatus}。首版不支持匿名/guest 访问，请检查账号密码。");

            var store = client.TreeConnect(_share, out var treeStatus);
            if (treeStatus != NTStatus.STATUS_SUCCESS || store is null)
                throw new IOException($"连接共享 \\{_server}\\{_share} 失败：{treeStatus}");
            _client = client;
            _store = store;
            
            Platforms.PlatformServices.Current.Log($"[SMB] \\\\{_server}\\{_share} 已连接：协商 MaxWriteSize={client.MaxWriteSize}，实际写入块={WriteChunkSize} 字节");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[SmbFileStorage] Connect/Login failed for {_server}: {ex.Message}");
            client.Disconnect();
            throw;
        }
    }

    private static (string Domain, string User) SplitUser(string username)
    {
        var idx = username.IndexOf('\\');
        return idx > 0 ? (username[..idx], username[(idx + 1)..]) : ("", username);
    }

    private void ResetConnection()
    {
        var store = _store;
        var client = _client;
        _store = null;
        _client = null;
        try { store?.Disconnect(); } catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[SmbFileStorage] Store disconnect failed: {ex.Message}"); }
        try { client?.Disconnect(); } catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[SmbFileStorage] Client disconnect failed: {ex.Message}"); }
    }

    
    private async Task<T> InvokeAsync<T>(Func<ISMBFileStore, T> action, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            EnsureConnected();
            return action(_store!);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            
            
            
            
            ResetConnection();
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static IOException SmbError(string operation, NTStatus status, string path)
        => new($"SMB {operation}失败（{path}）：{status}");

    public async Task<bool> ExistsAsync(string relativePath, CancellationToken ct = default)
    {
        var (dirPath, leaf) = PlanPath.Split(relativePath);
        var key = DirCacheKey(dirPath);
        if (_dirCache.TryGetValue(key, out var listing))
            return listing.TryGetValue(leaf, out var isDir) && !isDir;

        
        if (await InvokeAsync(store => TryListDir(store, key), ct))
            return _dirCache[key].TryGetValue(leaf, out var isDir2) && !isDir2;
        return await ProbeExistsAsync(relativePath, ct);
    }

    
    
    
    
    
    private bool TryListDir(ISMBFileStore store, string key)
    {
        if (_dirCache.ContainsKey(key)) return true;

        
        var openPath = key.Length == 0 ? "\\" : key;
        var status = store.CreateFile(out var handle, out _, openPath, AccessMask.GENERIC_READ,
            FileAttributes.Normal, ShareAccess.Read | ShareAccess.Write, CreateDisposition.FILE_OPEN,
            CreateOptions.FILE_DIRECTORY_FILE, null);
        if (status != NTStatus.STATUS_SUCCESS)
            return false;
        try
        {
            var queryStatus = store.QueryDirectory(out var entries, handle, "*", FileInformationClass.FileDirectoryInformation);
            if (queryStatus != NTStatus.STATUS_SUCCESS && queryStatus != NTStatus.STATUS_NO_MORE_FILES)
                return false;
            var listing = new ConcurrentDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in entries)
                if (entry is FileDirectoryInformation info && info.FileName is not "." and not "..")
                    listing[info.FileName] = info.FileAttributes.HasFlag(FileAttributes.Directory);
            _dirCache[key] = listing;
            return true;
        }
        finally
        {
            store.CloseFile(handle);
        }
    }

    
    private void UpdateDirCache(string relativePath, bool present, bool isDir = false)
    {
        var (dirPath, leaf) = PlanPath.Split(relativePath);
        if (!_dirCache.TryGetValue(DirCacheKey(dirPath), out var listing)) return;
        if (present) listing[leaf] = isDir;
        else listing.TryRemove(leaf, out _);
    }

    
    private Task<bool> ProbeExistsAsync(string relativePath, CancellationToken ct)
        => InvokeAsync(store =>
        {
            var path = ToSmbPath(relativePath);
            var status = store.CreateFile(out var handle, out _, path, AccessMask.GENERIC_READ,
                FileAttributes.Normal, ShareAccess.None, CreateDisposition.FILE_OPEN,
                CreateOptions.FILE_NON_DIRECTORY_FILE, null);
            if (status == NTStatus.STATUS_SUCCESS)
            {
                store.CloseFile(handle);
                return true;
            }
            if (status is NTStatus.STATUS_OBJECT_NAME_NOT_FOUND or NTStatus.STATUS_OBJECT_PATH_NOT_FOUND
                or NTStatus.STATUS_FILE_IS_A_DIRECTORY)
                return false;
            throw SmbError("查询", status, path);
        }, ct);

    public Task CreateDirectoryAsync(string relativePath, CancellationToken ct = default)
        => InvokeAsync<object?>(store =>
        {
            
            var segments = relativePath.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
            var dir = _baseSmbPath;
            foreach (var segment in segments)
            {
                var parent = dir;
                dir = string.IsNullOrEmpty(dir) ? segment : dir + '\\' + segment;
                if (_knownDirs.ContainsKey(dir)) continue;
                var status = store.CreateFile(out var handle, out _, dir, AccessMask.GENERIC_WRITE,
                    FileAttributes.Normal, ShareAccess.None, CreateDisposition.FILE_CREATE,
                    CreateOptions.FILE_DIRECTORY_FILE, null);
                if (status == NTStatus.STATUS_SUCCESS)
                    store.CloseFile(handle);
                else if (status is not (NTStatus.STATUS_OBJECT_NAME_COLLISION or NTStatus.STATUS_OBJECT_NAME_EXISTS))
                    throw SmbError("创建目录", status, dir);
                _knownDirs[dir] = true;
                
                if (_dirCache.TryGetValue(parent, out var parentListing))
                    parentListing[segment] = true;
            }
            return null;
        }, ct);

    public async Task<long> CopyFromAsync(IMediaSource source, string relativeTarget, IProgress<long>? progress = null, CancellationToken ct = default)
    {
        var path = ToSmbPath(relativeTarget);

        
        object? handle = null;
        await InvokeAsync<object?>(store =>
        {
            var status = store.CreateFile(out var h, out _, path, AccessMask.GENERIC_WRITE | AccessMask.SYNCHRONIZE,
                FileAttributes.Normal, ShareAccess.None, CreateDisposition.FILE_OVERWRITE_IF,
                CreateOptions.FILE_NON_DIRECTORY_FILE | CreateOptions.FILE_SYNCHRONOUS_IO_ALERT, null);
            if (status != NTStatus.STATUS_SUCCESS)
                throw SmbError("写入", status, path);
            handle = h;
            return null;
        }, ct);
        UpdateDirCache(relativeTarget, present: true);

        
        
        
        var writeChunk = WriteChunkSize;
        
        
        var bufA = System.Buffers.ArrayPool<byte>.Shared.Rent(writeChunk);
        var bufB = System.Buffers.ArrayPool<byte>.Shared.Rent(writeChunk);
        var buffers = new[] { bufA, bufB };
        Stream? src = null;
        Task<int>? prefetch = null;
        long offset = 0;
        try
        {
            src = source.OpenRead();
            var currentLen = await src.ReadAsync(buffers[0].AsMemory(0, writeChunk), ct);
            var cur = 0;
            while (currentLen > 0)
            {
                ct.ThrowIfCancellationRequested();
                var next = cur ^ 1;
                prefetch = Task.Run(() => src.ReadAsync(buffers[next].AsMemory(0, writeChunk), ct).AsTask(), ct);
                var buffer = buffers[cur];
                var len = currentLen;
                int written = 0;
                await InvokeAsync<object?>(store =>
                {
                    
                    
                    var payload = len == buffer.Length ? buffer : buffer[..len];
                    var writeStatus = store.WriteFile(out written, handle!, offset, payload);
                    if (writeStatus != NTStatus.STATUS_SUCCESS)
                        throw SmbError("写入", writeStatus, $"{path}（偏移 {offset}，长度 {len}，单次写入上限 {writeChunk}）");
                    if (written != len)
                        throw new IOException($"SMB 写入不完整（{path}，偏移 {offset}，应写 {len}，实写 {written}）");
                    return null;
                }, ct);
                offset += written;
                progress?.Report(offset);

                currentLen = await prefetch;
                prefetch = null;
                cur = next;
            }
            return offset;
        }
        finally
        {
            
            if (prefetch is not null)
            {
                try { await prefetch; }
                catch {  }
            }
            try { src?.Dispose(); }
            catch {  }

            System.Buffers.ArrayPool<byte>.Shared.Return(bufA);
            System.Buffers.ArrayPool<byte>.Shared.Return(bufB);

            
            if (_store is not null && handle is not null)
            {
                try { await InvokeAsync<object?>(s => { s.CloseFile(handle); return null; }, CancellationToken.None); }
                catch {  }
            }
        }
    }

    public async Task DeleteAsync(string relativePath, CancellationToken ct = default)
    {
        await InvokeAsync<object?>(store =>
        {
            var path = ToSmbPath(relativePath);
            var status = store.CreateFile(out var handle, out _, path, AccessMask.DELETE | AccessMask.SYNCHRONIZE,
                FileAttributes.Normal, ShareAccess.None, CreateDisposition.FILE_OPEN,
                CreateOptions.FILE_DELETE_ON_CLOSE | CreateOptions.FILE_SYNCHRONOUS_IO_ALERT, null);
            if (status == NTStatus.STATUS_OBJECT_NAME_NOT_FOUND)
                return null;
            if (status != NTStatus.STATUS_SUCCESS)
                throw SmbError("删除", status, path);
            store.CloseFile(handle);
            return null;
        }, ct);
        UpdateDirCache(relativePath, present: false);

        
        if (_knownDirs.TryRemove(ToSmbPath(relativePath), out _))
        {
            var (parentPath, leaf) = PlanPath.Split(relativePath);
            if (_dirCache.TryGetValue(DirCacheKey(parentPath), out var parentListing))
                parentListing.TryRemove(leaf, out _);
        }
    }

    public async Task MoveAsync(string relativeFrom, string relativeTo, bool overwrite, CancellationToken ct = default)
    {
        await InvokeAsync<object?>(store =>
        {
            var from = ToSmbPath(relativeFrom);
            var to = ToSmbPath(relativeTo);

            
            
            var status = store.CreateFile(out var handle, out _, from,
                AccessMask.DELETE | AccessMask.GENERIC_READ | AccessMask.SYNCHRONIZE,
                FileAttributes.Normal, ShareAccess.None, CreateDisposition.FILE_OPEN,
                CreateOptions.FILE_NON_DIRECTORY_FILE | CreateOptions.FILE_SYNCHRONOUS_IO_ALERT, null);
            if (status != NTStatus.STATUS_SUCCESS)
                throw SmbError("重命名(打开)", status, from);
            try
            {
                
                var renameStatus = store.SetFileInformation(handle,
                    new FileRenameInformationType2 { ReplaceIfExists = overwrite, FileName = to });
                if (renameStatus != NTStatus.STATUS_SUCCESS)
                {
                    
                    var legacyStatus = store.SetFileInformation(handle,
                        new FileRenameInformationType1 { ReplaceIfExists = overwrite, FileName = to });
                    if (legacyStatus != NTStatus.STATUS_SUCCESS)
                        throw SmbError("重命名", renameStatus, $"{from} → {to}（旧式重命名：{legacyStatus}）");
                }
            }
            finally
            {
                store.CloseFile(handle);
            }
            return null;
        }, ct);

        
        UpdateDirCache(relativeFrom, present: false);
        UpdateDirCache(relativeTo, present: true);
    }

    public Task SetModifiedUtcAsync(string relativePath, DateTime utc, CancellationToken ct = default)
        => InvokeAsync<object?>(store =>
        {
            var path = ToSmbPath(relativePath);
            var status = store.CreateFile(out var handle, out _, path, AccessMask.GENERIC_WRITE | AccessMask.SYNCHRONIZE,
                FileAttributes.Normal, ShareAccess.None, CreateDisposition.FILE_OPEN,
                CreateOptions.FILE_NON_DIRECTORY_FILE | CreateOptions.FILE_SYNCHRONOUS_IO_ALERT, null);
            if (status != NTStatus.STATUS_SUCCESS)
                throw SmbError("设置时间(打开)", status, path);
            try
            {
                
                var info = new FileBasicInformation
                {
                    CreationTime = new SetFileTime(mustNotChange: true),
                    LastAccessTime = new SetFileTime(mustNotChange: true),
                    ChangeTime = new SetFileTime(mustNotChange: true),
                    LastWriteTime = new SetFileTime(utc)
                };
                var infoStatus = store.SetFileInformation(handle, info);
                if (infoStatus != NTStatus.STATUS_SUCCESS)
                    throw SmbError("设置修改时间", infoStatus, path);
            }
            finally
            {
                store.CloseFile(handle);
            }
            return null;
        }, ct);

    
    public void Dispose()
    {
        ResetConnection();
        _knownDirs.Clear();
        _dirCache.Clear();
        _gate.Dispose();
    }
}
