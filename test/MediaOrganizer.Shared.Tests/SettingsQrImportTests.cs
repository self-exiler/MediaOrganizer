using MediaOrganizer.Core;
using MediaOrganizer.Core.Configuration;
using MediaOrganizer.Shared.Services;
using MediaOrganizer.Shared.ViewModels;

namespace MediaOrganizer.Shared.Tests;





public sealed class SettingsQrImportTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mo-shared-" + Guid.NewGuid().ToString("N"));

    private const string SmbQr = """
        {"format":"sharedesk-share","version":1,"protocol":"smb","name":"data",
         "host":"100.77.29.126","port":445,"address":"smb://100.77.29.126:445/data",
         "share":"data","username":"liuchen"}
        """;

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private (SettingsViewModel VM, FakeScanner Scanner) CreateVM(Action<AppConfig>? seed = null, string? scanned = SmbQr)
    {
        var state = new AppState(new AppConfig(), [],
            Path.Combine(_dir, "config.json"), Path.Combine(_dir, "patterns.json"));
        seed?.Invoke(state.Config);
        var scanner = new FakeScanner(scanned);
        return (new SettingsViewModel(state, null, scanner), scanner);
    }

    [Fact]
    public async Task 扫码成功_预填表单且密码留空_不落盘()
    {
        var (vm, _) = CreateVM();

        await vm.ScanImportCommand.ExecuteAsync(QrScanSource.Camera);

        Assert.True(vm.HasQrScanner);
        Assert.True(vm.EditingNetwork);
        Assert.Equal("data", vm.EditName);
        Assert.Equal(0, vm.EditTypeIndex);                       
        Assert.Equal(@"\\100.77.29.126\data", vm.EditAddress);
        Assert.Equal("liuchen", vm.EditUsername);
        Assert.Equal("", vm.EditPassword);                       
        Assert.Contains("不含密码", vm.NetworkHint);
    }

    [Fact]
    public async Task 扫码WebDAV_预填地址并提示https改写()
    {
        const string webDavQr = """
            {"format":"sharedesk-share","version":1,"protocol":"webdav","name":"下载",
             "host":"100.77.29.126","port":5006,"address":"http://100.77.29.126:5006/dav/%E4%B8%8B%E8%BD%BD",
             "share":"下载","username":"liuchen"}
            """;
        var (vm, _) = CreateVM(scanned: webDavQr);

        await vm.ScanImportCommand.ExecuteAsync(QrScanSource.Camera);

        Assert.True(vm.EditingNetwork);
        Assert.Equal(1, vm.EditTypeIndex);
        Assert.Equal("下载", vm.EditName);
        Assert.Equal("http://100.77.29.126:5006/dav/%E4%B8%8B%E8%BD%BD", vm.EditAddress);
        Assert.Contains("https", vm.NetworkHint);
    }

    [Fact]
    public async Task 名称与已有条目冲突_自动追加序号()
    {
        var (vm, _) = CreateVM(seed: config =>
        {
            config.NetworkProfiles.Add(new NetworkProfile { Name = "data", Type = NetworkType.Smb, Address = @"\\x\y" });
            config.NetworkProfiles.Add(new NetworkProfile { Name = "data 2", Type = NetworkType.Smb, Address = @"\\x\y" });
        });

        await vm.ScanImportCommand.ExecuteAsync(QrScanSource.Camera);

        Assert.Equal("data 3", vm.EditName);
    }

    [Fact]
    public async Task 扫码来源_相机与相册分别传递()
    {
        var (vm, scanner) = CreateVM();

        await vm.ScanImportCommand.ExecuteAsync(QrScanSource.Gallery);
        Assert.Equal(QrScanSource.Gallery, scanner.LastSource);

        await vm.ScanImportCommand.ExecuteAsync(QrScanSource.Camera);
        Assert.Equal(QrScanSource.Camera, scanner.LastSource);
    }

    [Fact]
    public async Task 取消扫码_不开表单()
    {
        var (vm, _) = CreateVM(scanned: null);

        await vm.ScanImportCommand.ExecuteAsync(QrScanSource.Camera);

        Assert.False(vm.EditingNetwork);
        Assert.Contains("取消", vm.NetworkHint);
    }

    [Fact]
    public async Task FTP二维码_拒绝且不开表单()
    {
        const string ftpQr = """
            {"format":"sharedesk-share","version":1,"protocol":"ftp","name":"data",
             "host":"100.77.29.126","port":21,"address":"ftp://100.77.29.126:21/",
             "tls":true,"share":"data","username":"liuchen"}
            """;
        var (vm, _) = CreateVM(scanned: ftpQr);

        await vm.ScanImportCommand.ExecuteAsync(QrScanSource.Camera);

        Assert.False(vm.EditingNetwork);
        Assert.Contains("FTP", vm.NetworkHint);
    }

    [Fact]
    public async Task 非ShareDesk二维码_提示未识别()
    {
        var (vm, _) = CreateVM(scanned: "https://example.com/anything");

        await vm.ScanImportCommand.ExecuteAsync(QrScanSource.Camera);

        Assert.False(vm.EditingNetwork);
        Assert.Contains("未识别", vm.NetworkHint);
    }

    [Fact]
    public async Task 版本过高_提示升级()
    {
        var json = SmbQr.Replace("\"version\":1", "\"version\":2");
        var (vm, _) = CreateVM(scanned: json);

        await vm.ScanImportCommand.ExecuteAsync(QrScanSource.Camera);

        Assert.False(vm.EditingNetwork);
        Assert.Contains("升级", vm.NetworkHint);
    }

    [Fact]
    public void 桌面未注入扫码器_隐藏入口且命令无副作用()
    {
        var state = new AppState(new AppConfig(), [],
            Path.Combine(_dir, "config.json"), Path.Combine(_dir, "patterns.json"));
        var vm = new SettingsViewModel(state);

        Assert.False(vm.HasQrScanner);

        vm.ScanImportCommand.Execute(QrScanSource.Camera);
        Assert.False(vm.EditingNetwork);
    }

    private sealed class FakeScanner(string? text) : IQrScanner
    {
        public QrScanSource? LastSource { get; private set; }

        public Task<string?> ScanAsync(QrScanSource source)
        {
            LastSource = source;
            return Task.FromResult(text);
        }
    }
}
