using System.Text;

namespace MediaOrganizer.Core.Storage;








public static class WebDavAddress
{
    
    private static readonly char[] InvisibleChars =
    [
        '\u200B', '\u200C', '\u200D', '\u2060', '\uFEFF', '\u00AD',
        '\u202A', '\u202B', '\u202C', '\u202D', '\u202E',
        '\u2066', '\u2067', '\u2068', '\u2069'
    ];

    
    public static string Sanitize(string address)
    {
        if (string.IsNullOrWhiteSpace(address))
            throw new ArgumentException("WebDAV 地址不能为空", nameof(address));

        var text = StripInvisible(address).Trim().Trim('\u00A0', '\u3000').Trim();

        
        var head = ToAsciiHalfWidth(text.Length <= 12 ? text : text[..12]).ToLowerInvariant();
        string scheme, rest;
        var delimIdx = head.IndexOf("://", StringComparison.Ordinal);
        if (delimIdx >= 0 && head.StartsWith("https://", StringComparison.Ordinal))
        {
            scheme = "https";
            rest = text[(delimIdx + 3)..];
        }
        else if (delimIdx >= 0 && head.StartsWith("http://", StringComparison.Ordinal))
        {
            scheme = "http";
            rest = text[(delimIdx + 3)..];
        }
        else
        {
            if (delimIdx >= 0) throw new ArgumentException("WebDAV 仅支持 http 或 https 地址");
            scheme = "http";
            rest = text;
        }

        
        var pathStart = -1;
        for (var i = 0; i < rest.Length; i++)
        {
            if (rest[i] is '/' or '／')
            {
                pathStart = i;
                break;
            }
        }

        var authority = ToAsciiHalfWidth(pathStart < 0 ? rest : rest[..pathStart]);
        var path = pathStart < 0 ? "/" : rest[pathStart..].Replace('／', '/');
        if (!path.StartsWith('/')) path = "/" + path;

        if (!Uri.TryCreate($"{scheme}://{authority}{path}", UriKind.Absolute, out var uri)
            || uri.HostNameType == UriHostNameType.Unknown
            || uri.UserInfo.Length != 0 || uri.Fragment.Length != 0 || uri.Query.Length != 0)
        {
            throw new ArgumentException("请使用不含账号、密码、查询参数和片段的 WebDAV 地址，格式为 http(s)://服务器:端口/路径");
        }

        return uri.GetLeftPart(UriPartial.Path);
    }

    private static string StripInvisible(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s)
        {
            if (Array.IndexOf(InvisibleChars, ch) < 0) sb.Append(ch);
        }
        return sb.ToString();
    }

    
    private static string ToAsciiHalfWidth(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s)
        {
            sb.Append(ch is >= '\uFF01' and <= '\uFF5E' ? (char)(ch - 0xFEE0) : ch);
        }
        return sb.ToString();
    }
}
