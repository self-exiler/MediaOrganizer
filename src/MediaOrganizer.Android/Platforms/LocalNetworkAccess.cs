using System.Net;
using System.Net.Sockets;
using MediaOrganizer.Core.Configuration;
using MediaOrganizer.Core.Storage;

namespace MediaOrganizer.Android.Platforms;


internal static class LocalNetworkAccess
{
    private static readonly IPNetwork[] LocalRanges =
    [
        IPNetwork.Parse("10.0.0.0/8"), IPNetwork.Parse("172.16.0.0/12"),
        IPNetwork.Parse("192.168.0.0/16"), IPNetwork.Parse("169.254.0.0/16"),
        IPNetwork.Parse("fc00::/7"), IPNetwork.Parse("fe80::/10")
    ];

    public static async Task<bool> RequiresPermissionAsync(NetworkProfile profile)
    {
        var host = profile.Type == NetworkType.Smb
            ? SmbFileStorage.ParseAddress(profile.Address).Server.Trim('[', ']')
            : new Uri(WebDavAddress.Sanitize(profile.Address)).DnsSafeHost;
        if (IPAddress.TryParse(host, out var ip)) return IsLocal(ip);
        host = host.TrimEnd('.');
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase)) return false;
        if (!host.Contains('.') || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)) return true;

        
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            return (await Dns.GetHostAddressesAsync(host, timeout.Token)).Any(IsLocal);
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException)
        {
            return false;
        }
    }

    private static bool IsLocal(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        return LocalRanges.Any(range => range.Contains(address));
    }
}
