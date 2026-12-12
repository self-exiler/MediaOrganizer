using System.Text.Json;
using MediaOrganizer.Core.Configuration;

namespace MediaOrganizer.Core.Storage;







public sealed class ShareQrPayload
{
    public string Format { get; set; } = "";
    public int Version { get; set; }

    
    public string Protocol { get; set; } = "";

    public string Name { get; set; } = "";

    
    public string Host { get; set; } = "";

    public int Port { get; set; }

    
    public string Address { get; set; } = "";

    
    public bool? Tls { get; set; }

    
    public string Share { get; set; } = "";

    public string Username { get; set; } = "";
}







public static class ShareQr
{
    public const string FormatId = "sharedesk-share";
    public const int SupportedVersion = 1;

    
    
    public const int SmbDefaultPort = 445;

    
    
    
    
    public static bool TryParse(string? raw, out ShareQrPayload payload, out string? error)
    {
        payload = null!;
        error = null;

        var trimmed = raw?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            error = "未识别到二维码内容";
            return false;
        }

        ShareQrPayload? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize(trimmed, AppJson.ShareQrPayload);
        }
        catch (JsonException)
        {
            parsed = null;
        }

        
        if (parsed is null || !string.Equals(parsed.Format, FormatId, StringComparison.Ordinal))
        {
            error = $"未识别的 ShareDesk 共享二维码（期望 format={FormatId}）";
            return false;
        }

        if (parsed.Version < 1)
        {
            error = "二维码内容无效（缺少版本号）";
            return false;
        }

        if (parsed.Version > SupportedVersion)
        {
            error = $"二维码格式版本过高（v{parsed.Version}），请升级应用";
            return false;
        }

        error = Validate(parsed);
        if (error is not null) return false;

        payload = parsed;
        return true;
    }

    
    private static string? Validate(ShareQrPayload payload)
    {
        payload.Protocol = payload.Protocol.Trim().ToLowerInvariant();
        payload.Host = payload.Host.Trim();
        payload.Name = payload.Name.Trim();
        payload.Share = payload.Share.Trim();
        payload.Username = payload.Username.Trim();

        if (payload.Protocol is not ("smb" or "webdav" or "ftp"))
            return $"二维码协议不支持：{payload.Protocol}（应为 smb/webdav/ftp）";
        if (payload.Port is < 1 or > 65535)
            return $"二维码端口无效：{payload.Port}（应为 1–65535）";
        if (payload.Host.Length == 0)
            return "二维码缺少服务器地址";
        if (payload.Host.Any(char.IsWhiteSpace) || payload.Host.AsSpan().IndexOfAny("@/?#") >= 0)
            return $"二维码服务器地址无效：{payload.Host}";
        if (payload.Username.Length == 0)
            return "二维码缺少登录账号";
        if (payload.Username.Any(char.IsControl))
            return "二维码登录账号包含非法字符";
        
        
        if (payload.Name.Length == 0 && payload.Share.Length == 0)
            return "二维码缺少共享名称";
        if (payload.Protocol == "webdav" && payload.Address.Trim().Length == 0)
            return "二维码缺少 WebDAV 地址";
        return null;
    }

    
    public static NetworkProfile ToNetworkProfile(ShareQrPayload payload)
    {
        var name = NameOrFallback(payload);
        return payload.Protocol switch
        {
            "smb" => payload.Port == SmbDefaultPort
                ? new NetworkProfile
                {
                    Name = name,
                    Type = NetworkType.Smb,
                    Address = $@"\\{payload.Host}\{ShareName(payload)}",
                    Username = payload.Username,
                    Password = ""
                }
                
                : throw new ArgumentException($"二维码为 {payload.Port} 端口的 SMB 共享，当前应用仅支持 445 端口"),
            "webdav" => new NetworkProfile
            {
                Name = name,
                Type = NetworkType.WebDav,
                
                Address = payload.Address.Trim(),
                Username = payload.Username,
                Password = ""
            },
            
            _ => throw new ArgumentException("二维码为 FTP 共享，当前应用暂不支持 FTP（仅支持 SMB/WebDAV）")
        };
    }

    
    
    private static string NameOrFallback(ShareQrPayload payload)
    {
        var name = payload.Name.Length > 0 ? payload.Name : payload.Share;
        if (name.Contains('\uFFFD')) name = $"{payload.Protocol} {payload.Host}";
        return name;
    }

    
    
    private static string ShareName(ShareQrPayload payload)
    {
        var share = payload.Share.Length > 0 ? payload.Share : payload.Name;
        if (share.AsSpan().IndexOfAny("\\/") >= 0)
            throw new ArgumentException($"二维码共享名无效：{share}");
        if (share.Contains('\uFFFD'))
            throw new ArgumentException("二维码共享名是乱码（生成端编码缺陷），请更新 ShareDesk 面板后重新生成二维码");
        return share;
    }
}
