using MediaOrganizer.Core.Configuration;
using MediaOrganizer.Core.Security;
using MediaOrganizer.Core.Sources;
using MediaOrganizer.Core.Storage;
using System.Net.Sockets;
using WebDAVClient.Helpers;

namespace MediaOrganizer.Core;


public static class StorageFactory
{
    
    public static IFileStorage CreateLocalStorage(string path)
        => Platforms.PlatformServices.Current.CreateLocalStorage(path);

    
    
    
    
    public static IFileStorage CreateTarget(AppConfig config, string? profileName = null)
    {
        var name = profileName ?? config.Paths.OutputNetworkProfile;
        if (string.IsNullOrEmpty(name))
            return CreateLocalStorage(config.Paths.OutputDir);

        
        var profile = config.NetworkProfiles.FirstOrDefault(p => p.Name == name)
            ?? throw new InvalidOperationException(
                $"输出网络位置「{name}」不存在（可能已被删除）。请在设置中重新配置，或在工作台改选输出目标。");
        return CreateProfileStorage(profile);
    }

    
    public static async Task<(bool Ok, string Message)> TestConnectionAsync(NetworkProfile profile, CancellationToken ct = default)
    {
        
        var probeDir = $".mo-test-{Guid.NewGuid():N}";
        var probeFile = probeDir + "/probe.txt";
        var created = false;
        IFileStorage? storage = null;
        try
        {
            
            storage = CreateProfileStorage(profile);
            var probe = new MemoryMediaSource("probe.txt", "ok"u8.ToArray());
            await storage.CreateDirectoryAsync(probeDir, ct);
            created = true;
            
            var written = await storage.CopyFromAsync(probe, probeFile, ct: ct);
            if (written != probe.Length) return (false, "校验失败：目标文件大小异常");
            return (true, "连接测试通过：认证成功，拥有写入权限");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (WebDAVException ex)
        {
            var code = ex.GetHttpCode();
            
            
            if (code is 405 or 501)
            {
                return (false, "连接失败：WebDAV 协议方法（PROPFIND/MKCOL）被拒绝 [HTTP " + code + "]。" +
                    "若地址无误，通常是链路上的代理/网关不支持 WebDAV——请换网络（WiFi↔移动数据）或关闭手机的系统代理/代理软件的 HTTP 代理模式后重试。");
            }
            var codeStr = code > 0 ? $" [HTTP {code}]" : "";
            return (false, $"连接失败{codeStr}：{ex.Message}");
        }
        catch (Exception ex)
        {
            
            
            if (FindSocketError(ex) is SocketError.HostNotFound or SocketError.TryAgain)
            {
                return (false, $"无法解析服务器主机名「{DisplayHost(profile)}」：请检查地址有无拼写错误或不可见字符（建议删除重输），并确认当前网络可访问该服务器。");
            }
            return (false, $"连接失败：{ex.Message}");
        }
        finally
        {
            if (storage is not null)
            {
                if (created)
                {
                    try { await storage.DeleteAsync(probeFile, CancellationToken.None); } catch {  }
                    try { await storage.DeleteAsync(probeDir, CancellationToken.None); } catch {  }
                }
                storage.Dispose();
            }
        }
    }

    
    private static SocketError? FindSocketError(Exception ex)
    {
        for (var e = ex; e is not null; e = e.InnerException)
        {
            if (e is SocketException sock) return sock.SocketErrorCode;
        }
        return null;
    }

    
    private static string DisplayHost(NetworkProfile profile)
    {
        if (profile.Type == NetworkType.WebDav)
        {
            try
            {
                return new Uri(WebDavAddress.Sanitize(profile.Address)).Host;
            }
            catch
            {
                
            }
        }
        return profile.Address;
    }

    public static IFileStorage CreateProfileStorage(NetworkProfile profile)
        => profile.Type switch
        {
            
            NetworkType.Smb => new SmbFileStorage(profile.Address, profile.Username, CredentialCrypto.Decrypt(profile.Password)),
            _ => new WebDavFileStorage(profile.Address, profile.Username, CredentialCrypto.Decrypt(profile.Password))
        };
}
