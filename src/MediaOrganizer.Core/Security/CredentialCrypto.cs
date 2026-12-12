using System.Text;
using MediaOrganizer.Core.Platforms;

namespace MediaOrganizer.Core.Security;


public static class CredentialCrypto
{
    public const string DpapiPrefix = "DPAPI:";
    public const string B64Prefix = "B64:";
    public const string KeystorePrefix = "KS:";

    private static ICredentialCrypto Provider => PlatformServices.Current.Credentials
        ?? throw new InvalidOperationException("尚未初始化平台凭据保护");

    public static string Encrypt(string plain)
        => string.IsNullOrEmpty(plain) ? "" : Provider.Encrypt(plain);

    public static string Decrypt(string stored)
    {
        if (string.IsNullOrEmpty(stored)) return "";
        if (stored.StartsWith(B64Prefix, StringComparison.Ordinal))
            return Encoding.UTF8.GetString(Convert.FromBase64String(stored[B64Prefix.Length..]));
        if (!stored.StartsWith(DpapiPrefix, StringComparison.Ordinal)
            && !stored.StartsWith(KeystorePrefix, StringComparison.Ordinal))
            return stored; 
        return Provider.Decrypt(stored);
    }
}
