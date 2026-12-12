using MediaOrganizer.Core;
using MediaOrganizer.Core.Configuration;
using MediaOrganizer.Core.Logging;
using MediaOrganizer.Shared.Services;
using MediaOrganizer.Shared.ViewModels;

namespace MediaOrganizer.Shared.Tests;

public sealed class WorkbenchAndSettingsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mo-settings-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private AppState Load() => AppState.Load(Path.Combine(_dir, "config.json"), Path.Combine(_dir, "patterns.json"));

    private sealed class NoPicker : IFolderPicker
    {
        public Task<string?> PickFolderAsync() => Task.FromResult<string?>(null);
    }

    [Fact]
    public void 切换模式后立即修改配置_两类数据均可重载()
    {
        var vm = new SettingsViewModel(Load());
        var pattern = vm.Patterns[0];
        pattern.Enabled = !pattern.Enabled;
        vm.MaxYearsPast = 42;
        vm.FlushPendingConfig();

        var restored = Load();
        Assert.Equal(42, restored.Config.Extraction.MaxYearsPast);
        Assert.Equal(pattern.Enabled, restored.Patterns.Single(p => p.Name == pattern.Name).Enabled);
    }

    [Fact]
    public void 恢复默认只失效一次()
    {
        var state = Load();
        var vm = new SettingsViewModel(state);
        var resets = 0;
        state.ChainChanged += () => resets++;
        vm.InitializeCommand.Execute(null);
        Assert.Equal(1, resets);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task 更换源或扫描范围后不能复用旧计划(bool changeSource)
    {
        var state = Load();
        state.Config.Paths.SourceDir = _dir;
        var workbench = new WorkbenchViewModel(state, new AppLogger(), new NoPicker(),
            () => CoreFactory.CreateAnalyzer(state.Config, state.Patterns), _dir);
        await workbench.AnalyzeCommand.ExecuteAsync(null);
        Assert.True(workbench.CanExecute);

        if (changeSource) workbench.SourceDir = Path.Combine(_dir, "another");
        else
        {
            var settings = new SettingsViewModel(state);
            settings.ScanAllFiles = !settings.ScanAllFiles;
            settings.FlushPendingConfig();
        }

        Assert.False(workbench.CanExecute);
        Assert.False(workbench.HasResult);
        Assert.Null(workbench.LastReportText);
    }

    [Fact]
    public async Task 已失效的网络目标不会静默切换成本地目录()
    {
        var state = Load();
        state.Config.Paths.OutputNetworkProfile = "missing";
        state.Config.Paths.SourceDir = state.Config.Paths.OutputDir = _dir;
        var vm = new WorkbenchViewModel(state, new AppLogger(), new NoPicker(),
            () => CoreFactory.CreateAnalyzer(state.Config, state.Patterns), _dir);

        Assert.False(vm.IsLocalTarget);
        await vm.AnalyzeCommand.ExecuteAsync(null);
        await vm.ExecuteFilesCommand.ExecuteAsync(null);
        Assert.Contains("失效", vm.StatusText);
        Assert.Equal("missing", state.Config.Paths.OutputNetworkProfile);
        vm.OutputTargetIndex = 0;
        Assert.True(vm.IsLocalTarget);
        Assert.Single(vm.OutputTargetOptions);
    }

    [Fact]
    public void 修改服务器不得沿用旧密码()
    {
        var state = Load();
        state.Config.NetworkProfiles.Add(new NetworkProfile
        {
            Type = NetworkType.WebDav, Name = "NAS", Address = "https://original.example/dir", Password = "B64:cA=="
        });
        var vm = new SettingsViewModel(state);
        vm.BeginEditNetworkCommand.Execute(vm.NetworkProfiles.Single());
        vm.EditAddress = "https://other.example/dir";
        vm.SaveNetworkCommand.Execute(null);
        Assert.True(vm.EditingNetwork);
        Assert.Contains("重新输入", vm.NetworkHint);
        Assert.Equal("https://original.example/dir", state.Config.NetworkProfiles.Single().Address);
    }
}
