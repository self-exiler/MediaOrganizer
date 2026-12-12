using MediaOrganizer.Core.Configuration;
using MediaOrganizer.Core.Storage;

namespace MediaOrganizer.Core.Tests;





public sealed class ShareQrTests
{
    private const string SmbJson = """
        {"format":"sharedesk-share","version":1,"protocol":"smb","name":"data",
         "host":"100.77.29.126","port":445,"address":"smb://100.77.29.126:445/data",
         "share":"data","username":"liuchen"}
        """;

    private const string FtpsJson = """
        {"format":"sharedesk-share","version":1,"protocol":"ftp","name":"data",
         "host":"100.77.29.126","port":21,"address":"ftp://100.77.29.126:21/",
         "tls":true,"share":"data","username":"liuchen"}
        """;

    private const string WebDavJson = """
        {"format":"sharedesk-share","version":1,"protocol":"webdav","name":"下载",
         "host":"100.77.29.126","port":5006,"address":"http://100.77.29.126:5006/dav/%E4%B8%8B%E8%BD%BD",
         "share":"下载","username":"liuchen"}
        """;

    [Theory]
    [InlineData(SmbJson)]
    [InlineData(FtpsJson)]
    [InlineData(WebDavJson)]
    public void TryParse_规范完整示例_解析成功(string json)
    {
        var ok = ShareQr.TryParse(json, out var payload, out var error);

        Assert.True(ok, error);
        Assert.Equal(ShareQr.FormatId, payload.Format);
        Assert.Equal(1, payload.Version);
        Assert.Equal("liuchen", payload.Username);
        Assert.Null(error);
    }

    [Fact]
    public void TryParse_format字面量按规范原样匹配_改写大小写按未识别处理()
    {
        
        var ok = ShareQr.TryParse(SmbJson.Replace("sharedesk-share", "ShareDesk-Share"), out _, out _);

        Assert.False(ok);
    }

    [Fact]
    public void ToNetworkProfile_SMB_转UNC地址且口令留空()
    {
        ShareQr.TryParse(SmbJson, out var payload, out _);
        var profile = ShareQr.ToNetworkProfile(payload);

        Assert.Equal(NetworkType.Smb, profile.Type);
        Assert.Equal(@"\\100.77.29.126\data", profile.Address);
        Assert.Equal("liuchen", profile.Username);
        Assert.Equal("", profile.Password);
        Assert.Equal("data", profile.Name);
        
        var (server, share, _) = SmbFileStorage.ParseAddress(profile.Address);
        Assert.Equal("100.77.29.126", server);
        Assert.Equal("data", share);
    }

    [Fact]
    public void ToNetworkProfile_裸IPv6主机_原样进UNC()
    {
        var json = SmbJson.Replace("100.77.29.126", "fd7a:115c:a1e0::1");
        ShareQr.TryParse(json, out var payload, out _);
        var profile = ShareQr.ToNetworkProfile(payload);

        Assert.Equal(@"\\fd7a:115c:a1e0::1\data", profile.Address);
        var (server, share, _) = SmbFileStorage.ParseAddress(profile.Address);
        Assert.Equal("fd7a:115c:a1e0::1", server);
        Assert.Equal("data", share);
    }

    [Fact]
    public void ToNetworkProfile_SMB非445端口_明确拒绝()
    {
        var json = SmbJson.Replace("\"port\":445", "\"port\":5445");
        ShareQr.TryParse(json, out var payload, out _);

        var ex = Assert.Throws<ArgumentException>(() => ShareQr.ToNetworkProfile(payload));
        Assert.Contains("445", ex.Message);
    }

    [Fact]
    public void ToNetworkProfile_WebDAV_地址原样保留中文路径编码()
    {
        ShareQr.TryParse(WebDavJson, out var payload, out _);
        var profile = ShareQr.ToNetworkProfile(payload);

        Assert.Equal(NetworkType.WebDav, profile.Type);
        Assert.Equal("http://100.77.29.126:5006/dav/%E4%B8%8B%E8%BD%BD", profile.Address);
        Assert.Equal("下载", profile.Name);
    }

    [Fact]
    public void ToNetworkProfile_FTP_明确暂不支持()
    {
        ShareQr.TryParse(FtpsJson, out var payload, out _);

        var ex = Assert.Throws<ArgumentException>(() => ShareQr.ToNetworkProfile(payload));
        Assert.Contains("FTP", ex.Message);
    }

    [Fact]
    public void ToNetworkProfile_Share缺失时兜底Name()
    {
        var json = SmbJson.Replace("\"share\":\"data\",", "");
        ShareQr.TryParse(json, out var payload, out _);
        var profile = ShareQr.ToNetworkProfile(payload);

        Assert.Equal("data", profile.Name);
        Assert.EndsWith(@"\data", profile.Address);
    }

    [Theory]
    [InlineData("不是json文本")]
    [InlineData("[1,2,3]")]
    [InlineData("{\"format\":\"other-format\",\"version\":1}")]
    [InlineData("null")]
    public void TryParse_非ShareDesk内容_统一按未识别处理(string raw)
    {
        var ok = ShareQr.TryParse(raw, out var payload, out var error);

        Assert.False(ok);
        Assert.Null(payload);
        Assert.Contains("未识别", error);
    }

    [Fact]
    public void TryParse_版本过高_提示升级()
    {
        var json = SmbJson.Replace("\"version\":1", "\"version\":2");
        var ok = ShareQr.TryParse(json, out var payload, out var error);

        Assert.False(ok);
        Assert.Null(payload);
        Assert.Contains("升级", error);
    }

    [Fact]
    public void TryParse_版本缺失_内容无效()
    {
        var json = SmbJson.Replace("\"version\":1,", "");
        var ok = ShareQr.TryParse(json, out var payload, out var error);

        Assert.False(ok);
        Assert.Null(payload);
        Assert.Contains("版本", error);
    }

    [Fact]
    public void TryParse_协议未知_提示不支持()
    {
        var json = SmbJson.Replace("\"protocol\":\"smb\"", "\"protocol\":\"nfs\"");
        var ok = ShareQr.TryParse(json, out var payload, out var error);

        Assert.False(ok);
        Assert.Contains("协议", error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(65536)]
    public void TryParse_端口越界_拒绝(int port)
    {
        var json = SmbJson.Replace("\"port\":445", $"\"port\":{port}");
        var ok = ShareQr.TryParse(json, out var payload, out var error);

        Assert.False(ok);
        Assert.Contains("端口", error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("nas.local/path")]
    [InlineData("user@host")]
    [InlineData("host with space")]
    public void TryParse_主机非法_拒绝(string host)
    {
        var json = SmbJson.Replace("100.77.29.126", host);
        var ok = ShareQr.TryParse(json, out var payload, out var error);

        Assert.False(ok);
        Assert.Contains("服务器地址", error);
    }

    [Fact]
    public void TryParse_账号含控制字符_拒绝()
    {
        
        
        var json = SmbJson.Replace("liuchen", "liu\\u0000chen");
        var ok = ShareQr.TryParse(json, out var payload, out var error);

        Assert.False(ok);
        Assert.Contains("账号", error);
    }

    [Fact]
    public void TryParse_空输入_拒绝()
    {
        Assert.False(ShareQr.TryParse(null, out _, out var error1));
        Assert.False(ShareQr.TryParse("   \n", out _, out var error2));
        Assert.False(ShareQr.TryParse("", out _, out var error3));
        Assert.NotEmpty(error1!);
        Assert.NotEmpty(error2!);
        Assert.NotEmpty(error3!);
    }

    [Fact]
    public void ToNetworkProfile_乱码名称_退回协议主机兜底名()
    {
        
        
        var json = WebDavJson.Replace("\"name\":\"下载\"", "\"name\":\"��\"")
            .Replace("\"share\":\"下载\"", "\"share\":\"��\"");
        ShareQr.TryParse(json, out var payload, out _);
        var profile = ShareQr.ToNetworkProfile(payload);

        Assert.Equal("webdav 100.77.29.126", profile.Name);
        Assert.Equal("http://100.77.29.126:5006/dav/%E4%B8%8B%E8%BD%BD", profile.Address);
    }

    [Fact]
    public void ToNetworkProfile_SMB乱码共享名_明确拒绝()
    {
        var json = SmbJson.Replace("\"share\":\"data\"", "\"share\":\"��\"");
        ShareQr.TryParse(json, out var payload, out _);

        var ex = Assert.Throws<ArgumentException>(() => ShareQr.ToNetworkProfile(payload));
        Assert.Contains("乱码", ex.Message);
    }
}
