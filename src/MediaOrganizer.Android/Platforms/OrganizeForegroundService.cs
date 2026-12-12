using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.App;

namespace MediaOrganizer.Android.Platforms;













[Service(Name = "org.mediaorganizer.android.organize",
    Exported = false,
    ForegroundServiceType = global::Android.Content.PM.ForegroundService.TypeDataSync)]
public sealed class OrganizeForegroundService : Service
{
    public const string ActionCancel = "org.mediaorganizer.android.action.CANCEL_ORGANIZE";
    private const int NotificationId = 0x4d4f;
    private const int SummaryNotificationId = 0x4d50;

    private readonly Handler _mainHandler = new(Looper.MainLooper!);
    private bool _subscribed;

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        var host = OrganizeJobHost.Current;

        if (intent?.Action == ActionCancel)
        {
            host?.Cancel();
            if (host?.IsJobRunning != true) FinalizeAndStop("任务已结束");
            return StartCommandResult.NotSticky;
        }

        if (host is null || !host.IsJobRunning)
        {
            
            FinalizeAndStop("任务已结束");
            return StartCommandResult.NotSticky;
        }

        
        _finalized = false;
        
        StartForeground(NotificationId, BuildNotification(host), global::Android.Content.PM.ForegroundService.TypeDataSync);

        if (!_subscribed)
        {
            _subscribed = true;
            host.StateChanged += OnHostStateChanged;
            host.Finished += OnHostFinished;
            
            if (!host.IsJobRunning)
                FinalizeAndStop("任务已结束");
        }
        return StartCommandResult.NotSticky;
    }

    private void OnHostStateChanged()
    {
        var host = OrganizeJobHost.Current;
        if (host is null || !host.IsJobRunning) return;
        var notification = BuildNotification(host);
        _mainHandler.Post(() =>
        {
            if (!_finalized && host.IsJobRunning) NotifyOrIgnore(NotificationId, notification);
        });
    }

    private void OnHostFinished(string outcome) => FinalizeAndStop(outcome);

    private bool _finalized;

    private void FinalizeAndStop(string outcome)
    {
        
        if (_finalized) return;
        _finalized = true;
        Unsubscribe();
        _mainHandler.Post(() =>
        {
            if (!_finalized) return; 
            
            StopForeground(StopForegroundFlags.Remove);
            
            
            var builder = new NotificationCompat.Builder(this, NotificationChannels.OrganizeChannelId)!;
            builder.SetSmallIcon(Resource.Mipmap.ic_launcher);
            builder.SetContentTitle("MediaOrganizer");
            builder.SetContentText(outcome);
            builder.SetContentIntent(BuildContentIntent());
            builder.SetAutoCancel(true);
            NotifyOrIgnore(SummaryNotificationId, builder.Build()!);
            StopSelf();
        });
    }

    public override void OnDestroy()
    {
        Unsubscribe();
        base.OnDestroy();
    }

    private void Unsubscribe()
    {
        if (!_subscribed) return;
        _subscribed = false;
        var host = OrganizeJobHost.Current;
        if (host is null) return;
        host.StateChanged -= OnHostStateChanged;
        host.Finished -= OnHostFinished;
    }

    private Notification BuildNotification(OrganizeJobHost host)
    {
        var (title, detail, fraction) = host.Snapshot();
        var builder = new NotificationCompat.Builder(this, NotificationChannels.OrganizeChannelId)!;
        builder.SetSmallIcon(Resource.Mipmap.ic_launcher);
        builder.SetContentTitle(title);
        builder.SetContentText(detail);
        builder.SetContentIntent(BuildContentIntent());
        builder.SetOnlyAlertOnce(true);
        builder.SetOngoing(true);
        builder.AddAction(0, "停止", BuildCancelIntent());
        if (fraction is { } f && f >= 0)
            builder.SetProgress(100, Math.Clamp((int)(f * 100), 0, 100), false);
        else
            builder.SetProgress(0, 0, true); 
        return builder.Build()!;
    }

    
    
    private PendingIntent BuildContentIntent()
        => PendingIntent.GetActivity(this, 0, new Intent(this, typeof(MainActivity)),
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable)!;

    private PendingIntent BuildCancelIntent()
        => PendingIntent.GetService(this, 1,
            new Intent(this, typeof(OrganizeForegroundService)).SetAction(ActionCancel),
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable)!;

    private void NotifyOrIgnore(int id, Notification notification)
    {
        var manager = NotificationManagerCompat.From(this);
        if (manager is null) return; 
        try
        {
            manager.Notify(id, notification);
        }
        catch (Exception ex)
        {
            
            System.Diagnostics.Debug.WriteLine($"[OrganizeForegroundService] 通知发送失败：{ex.Message}");
        }
    }

    
    
    public override void OnTimeout(int startId, global::Android.Content.PM.ForegroundService fgsType)
        => OnTimeout(startId);

    public override void OnTimeout(int startId)
    {
        OrganizeJobHost.Current?.CancelBySystemTimeout();
        FinalizeAndStop("已达系统后台时长上限，任务已停止；重新执行会跳过已完成文件");
    }
}
