using Android.Content;
using Android.OS;

namespace MediaOrganizer.Android.Platforms;





public sealed class WakeLockHolder : IDisposable
{
    private PowerManager.WakeLock? _lock;
    private static readonly long TimeoutMillis = 4L * 60 * 60 * 1000;

    public void Acquire()
    {
        if (_lock?.IsHeld == true) return;
        var pm = (PowerManager?)global::Android.App.Application.Context.GetSystemService(Context.PowerService);
        _lock = pm?.NewWakeLock(WakeLockFlags.Partial, "mediaorganizer:organize");
        _lock?.SetReferenceCounted(false);
        _lock?.Acquire(TimeoutMillis);
    }

    public void Release()
    {
        try
        {
            if (_lock?.IsHeld == true) _lock.Release();
        }
        catch
        {
            
        }
        _lock = null;
    }

    public void Dispose() => Release();
}
