using Android.Content;
using Android.Net.Wifi;
using Android.OS;
using MediaOrganizer.Core.Models;
using MediaOrganizer.Core;
using MediaOrganizer.Core.Analysis;
using MediaOrganizer.Core.Execution;
using MediaOrganizer.Core.Platforms;
using MediaOrganizer.Shared.Services;

namespace MediaOrganizer.Android.Platforms;


public sealed class OrganizeJobHost : IJobHost
{
    public static OrganizeJobHost? Current { get; internal set; }

    private readonly IConfirmDialog _confirm;
    private readonly object _sync = new();
    private CancellationTokenSource? _cts;
    private volatile bool _systemTimeout;
    private bool _batteryHintShown;
    private JobKind _kind;
    private DateTimeOffset _startedAt;
    
    
    private global::Android.Net.Wifi.WifiManager.WifiLock? _wifiLock;

    
    
    private volatile string _phaseText = "";
    private double _progressFraction = -1; 
    private long _lastNotifyTicks;

    public bool IsJobRunning
    {
        get { lock (_sync) return _cts is not null; }
    }

    
    public event Action? StateChanged;

    
    public event Action<string>? Finished;

    public OrganizeJobHost(IConfirmDialog confirm) => _confirm = confirm;

    private enum JobKind { Analyze, Execute }

    public Task<AnalysisResult> AnalyzeAsync(OrganizeSession session, string sourceDir, string outputRoot,
        IProgress<AnalysisProgress> progress)
        => RunJobAsync(JobKind.Analyze, ct => session.AnalyzeAsync(sourceDir, outputRoot,
            new Progress<AnalysisProgress>(p =>
            {
                if (ct.IsCancellationRequested) return;
                _phaseText = $"已处理 {p.Processed}/{p.Total}";
                _progressFraction = p.Total == 0 ? -1 : (double)p.Processed / p.Total;
                RaiseStateChanged();
                progress.Report(p);
            }), ct), _ => "分析完成，回应用查看结果");

    public Task<FileOperationResult> ExecuteAsync(OrganizeSession session, IProgress<double> progress)
        => RunJobAsync(JobKind.Execute, ct => session.ExecuteAsync(new Progress<double>(p =>
        {
            if (ct.IsCancellationRequested) return;
            _phaseText = $"进度 {p:P0}";
            _progressFraction = p;
            RaiseStateChanged();
            progress.Report(p);
        }), ct), JobText.DescribeExecution);

    public void Cancel()
    {
        lock (_sync) _cts?.Cancel();
    }

    public void CancelBySystemTimeout()
    {
        _systemTimeout = true;
        Cancel();
    }

    public (string Title, string Detail, double? Fraction) Snapshot()
    {
        lock (_sync)
        {
            if (_cts is null) return ("MediaOrganizer", "", null);
            var elapsed = DateTimeOffset.Now - _startedAt;
            var elapsedText = elapsed.TotalHours >= 1
                ? $"{(int)elapsed.TotalHours}小时{elapsed.Minutes}分{elapsed.Seconds}秒"
                : $"{(int)elapsed.TotalMinutes}分{elapsed.Seconds}秒";
            var title = _kind == JobKind.Analyze ? "MediaOrganizer 分析中" : "MediaOrganizer 备份中";
            return (title, $"{_phaseText} · 已用 {elapsedText}", _progressFraction);
        }
    }

    private async Task<T> RunJobAsync<T>(JobKind kind, Func<CancellationToken, Task<T>> job, Func<T, string> describe)
    {
        using var cts = new CancellationTokenSource();
        lock (_sync)
        {
            if (_cts is not null) throw new InvalidOperationException("已有任务在运行");
            _cts = cts;
            _systemTimeout = false;
            _kind = kind;
            _startedAt = DateTimeOffset.Now;
            _phaseText = kind == JobKind.Analyze ? "正在扫描分析…" : "正在启动备份…";
            _progressFraction = -1;
        }

        var outcome = "任务已结束";
        try
        {
            AcquireWifiLock();
            StartForegroundService();
            MaybeHintBatteryWhitelist();
            RaiseStateChanged(force: true);
            var result = await job(cts.Token);
            outcome = describe(result);
            return result;
        }
        catch (System.OperationCanceledException)
        {
            outcome = _systemTimeout ? "已达系统后台时长上限，任务已停止" : "任务已取消，已完成文件保留";
            throw;
        }
        catch (Exception ex)
        {
            outcome = $"任务失败：{ex.Message}";
            throw;
        }
        finally
        {
            ReleaseWifiLock();
            lock (_sync) _cts = null;
            Finished?.Invoke(outcome);
        }
    }

    private void StartForegroundService()
    {
        try
        {
            var context = global::Android.App.Application.Context;
            context.StartForegroundService(new Intent(context, typeof(OrganizeForegroundService)));
        }
        catch (Exception ex)
        {
            
            PlatformServices.Current.Log($"[JobHost] 前台服务启动失败，任务继续但退后台可能被系统回收：{ex.Message}");
        }
    }

    
    private void MaybeHintBatteryWhitelist()
    {
        if (_batteryHintShown) return;
        _batteryHintShown = true;
        try
        {
            var context = global::Android.App.Application.Context;
            var pm = (PowerManager?)context.GetSystemService(Context.PowerService);
            if (pm is null || pm.IsIgnoringBatteryOptimizations(context.PackageName)) return;
            _ = Task.Run(async () =>
            {
                await Task.Delay(1500); 
                if (!IsJobRunning) return;
                var go = await _confirm.ConfirmAsync("后台备份稳定性建议",
                    "本机未将 MediaOrganizer 加入电池优化白名单。锁屏后部分系统（荣耀/华为等）仍可能终止备份。\n\n是否打开系统设置进行配置？");
                if (!go) return;
                var activity = MainActivity.Instance;
                if (activity is null) return;
                activity.RunOnUiThread(() =>
                {
                    try
                    {
                        activity.StartActivity(new Intent(global::Android.Provider.Settings.ActionIgnoreBatteryOptimizationSettings));
                    }
                    catch (Exception ex)
                    {
                        PlatformServices.Current.Log($"[JobHost] 打开电池优化设置失败：{ex.Message}");
                    }
                });
            });
        }
        catch (Exception ex)
        {
            PlatformServices.Current.Log($"[JobHost] 电池优化检查失败：{ex.Message}");
        }
    }

    private void AcquireWifiLock()
    {
        try
        {
            var wifi = (global::Android.Net.Wifi.WifiManager?)global::Android.App.Application.Context.GetSystemService(Context.WifiService);
            if (wifi is null) return;
            var @lock = wifi.CreateWifiLock(global::Android.Net.WifiMode.FullHighPerf, "mediaorganizer:wifi");
            if (@lock is null) return;
            @lock.SetReferenceCounted(false);
            @lock.Acquire();
            _wifiLock = @lock;
        }
        catch (Exception ex)
        {
            PlatformServices.Current.Log($"[JobHost] WifiLock 获取失败：{ex.Message}");
        }
    }

    private void ReleaseWifiLock()
    {
        try { _wifiLock?.Release(); }
        catch {  }
        _wifiLock = null;
    }

    private void RaiseStateChanged(bool force = false)
    {
        if (!force)
        {
            var now = System.Environment.TickCount64; 
            var last = Interlocked.Read(ref _lastNotifyTicks);
            if (now - last < 500) return;
            Interlocked.Exchange(ref _lastNotifyTicks, now);
        }
        StateChanged?.Invoke();
    }
}
