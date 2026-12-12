using MediaOrganizer.Core;
using MediaOrganizer.Core.Configuration;
using MediaOrganizer.Core.Security;
using MediaOrganizer.Core.Storage;
using MediaOrganizer.Desktop.Services;

namespace MediaOrganizer.Core.Tests;

public class CredentialCryptoTests
{
    [Fact]
    public void 桌面凭据仅用当前用户密钥()
    {
        var crypto = new DesktopCredentialCrypto();
        if (!OperatingSystem.IsWindows())
        {
            Assert.Throws<PlatformNotSupportedException>(() => crypto.Encrypt("secret"));
            return;
        }

        const string plain = "P@ssw0rd123中文";
        var encrypted = crypto.Encrypt(plain);
        Assert.StartsWith(CredentialCrypto.DpapiPrefix, encrypted);
        Assert.DoesNotContain(plain, encrypted);
        Assert.Equal(plain, crypto.Decrypt(encrypted));
        Assert.Throws<System.Security.Cryptography.CryptographicException>(() => crypto.Decrypt("KS:YWJj"));
    }

    [Fact]
    public void 空串原样返回()
    {
        Assert.Equal("", CredentialCrypto.Encrypt(""));
        Assert.Equal("", CredentialCrypto.Decrypt(""));
    }

    [Fact]
    public void 兼容旧明文()
    {
        Assert.Equal("legacy", CredentialCrypto.Decrypt("legacy"));
    }

    [Fact]
    public void 兼容旧Base64密码()
        => Assert.Equal("abc", CredentialCrypto.Decrypt("B64:YWJj"));
}

public class StorageFactoryTests
{
    [Theory]
    [InlineData(NetworkType.Smb, @"\\nas\photos", true)]
    [InlineData(NetworkType.Smb, @"\\192.168.0.10\photos", true)]
    [InlineData(NetworkType.WebDav, "https://server.local/dav", true)]
    [InlineData(NetworkType.WebDav, "https://172.31.0.5/dav", true)]
    [InlineData(NetworkType.WebDav, "https://[fd00::1]/dav", true)]
    [InlineData(NetworkType.WebDav, "https://203.0.113.5/dav", false)]
    [InlineData(NetworkType.WebDav, "http://127.0.0.1:8080/", false)]
    public async Task 按目标识别本地网络且无需真实连接(NetworkType type, string address, bool expected)
    {
        var profile = new NetworkProfile { Type = type, Address = address };
        Assert.Equal(expected, await MediaOrganizer.Android.Platforms.LocalNetworkAccess.RequiresPermissionAsync(profile));
    }

    [Fact]
    public void 未选网络位置时用本地存储()
    {
        var config = new AppConfig { Paths = new PathsConfig { OutputDir = @"D:\out" } };
        using var storage = StorageFactory.CreateTarget(config, profileName: null);
        Assert.IsType<LocalFileStorage>(storage);
    }

    [Fact]
    public void 选中SMB配置时用Smb存储()
    {
        var config = new AppConfig();
        config.NetworkProfiles.Add(new NetworkProfile
        {
            Name = "nas", Type = NetworkType.Smb, Address = @"\\192.168.1.10\photos",
            Username = "u", Password = "B64:cA=="
        });
        using var storage = StorageFactory.CreateTarget(config, "nas");
        Assert.IsType<SmbFileStorage>(storage);
    }

    [Fact]
    public void 选中WebDAV配置时用WebDav存储()
    {
        var config = new AppConfig();
        config.NetworkProfiles.Add(new NetworkProfile
        {
            Name = "wd", Type = NetworkType.WebDav, Address = "https://dav.example.com/photos",
            Username = "u", Password = "B64:cA=="
        });
        using var storage = StorageFactory.CreateTarget(config, "wd");
        Assert.IsType<WebDavFileStorage>(storage);
    }
}
