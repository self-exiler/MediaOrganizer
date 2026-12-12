using System.Security.Cryptography;
using System.Text;
using MediaOrganizer.Core.Platforms;
using MediaOrganizer.Core.Security;

namespace MediaOrganizer.Desktop.Services;

internal sealed class DesktopCredentialCrypto : ICredentialCrypto
{
    public string Encrypt(string plain)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("保存桌面凭据需要 Windows DPAPI");
        var encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), null, DataProtectionScope.CurrentUser);
        return CredentialCrypto.DpapiPrefix + Convert.ToBase64String(encrypted);
    }

    public string Decrypt(string stored)
    {
        if (!OperatingSystem.IsWindows() || !stored.StartsWith(CredentialCrypto.DpapiPrefix, StringComparison.Ordinal))
            throw new CryptographicException("此密码属于其他平台，请重新输入");
        var bytes = Convert.FromBase64String(stored[CredentialCrypto.DpapiPrefix.Length..]);
        return Encoding.UTF8.GetString(ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser));
    }
}
