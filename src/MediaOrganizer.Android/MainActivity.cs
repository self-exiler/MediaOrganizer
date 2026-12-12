using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using Avalonia.Android;
using MediaOrganizer.Android.Platforms;
using MediaOrganizer.Core.Configuration;

namespace MediaOrganizer.Android;


public static class RequestCodes
{
    public const int FolderPick = 0x1001;
    public const int CreateDocument = 0x1002;
    public const int PostNotifications = 0x1003;
    public const int AllFilesAccess = 0x1004;
    public const int ScanQr = 0x1005;
    public const int PickQrImage = 0x1006;
    
    
    public const int LocalNetwork = 0x1007;
}





[Application]
public class Application(IntPtr javaReference, JniHandleOwnership transfer) : AvaloniaAndroidApplication<App>(javaReference, transfer)
{
    public override void OnCreate()
    {
        
        CrashLogger.Install(this);
        base.OnCreate();
        
        NotificationChannels.EnsureCreated(this);
    }

}





[Activity(
    Label = "MediaOrganizer",
    Theme = "@style/MyTheme.NoActionBar",
    Icon = "@mipmap/ic_launcher",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTop,
    
    
    
    WindowSoftInputMode = global::Android.Views.SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode
        | ConfigChanges.KeyboardHidden | ConfigChanges.SmallestScreenSize)]
public class MainActivity : AvaloniaMainActivity
{
    
    private static readonly Dictionary<int, Action<Intent?>> Pending = new();
    
    
    
    
    
    private const string LocalNetworkPermission = "android.permission.ACCESS_LOCAL_NETWORK";
    private static TaskCompletionSource<bool>? _networkRequest;
    private DrawerBackCallback? _backCallback;

    public static MainActivity? Instance { get; private set; }

    public ContentResolver Resolver => ContentResolver!;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        
        
        Instance = this;
        ((App)Avalonia.Application.Current!).InitializeApp(this);
        base.OnCreate(savedInstanceState);

        
        
        _backCallback = new DrawerBackCallback();
        OnBackPressedDispatcher.AddCallback(this, _backCallback);
        if (App.Main is { } main)
        {
            SyncBackCallback(main);
            main.PropertyChanged += OnMainPropertyChanged;
        }

        
        
        if (CheckSelfPermission(global::Android.Manifest.Permission.PostNotifications) != Permission.Granted)
            RequestPermissions([global::Android.Manifest.Permission.PostNotifications], RequestCodes.PostNotifications);
    }

    private void SyncBackCallback(ViewModels.MainViewModel main)
        => _backCallback!.Enabled = main.DrawerOpen || main.SelectedPage != 0;

    private void OnMainPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is ViewModels.MainViewModel main &&
            e.PropertyName is nameof(ViewModels.MainViewModel.DrawerOpen) or nameof(ViewModels.MainViewModel.SelectedPage))
            SyncBackCallback(main);
    }

    protected override void OnStop()
    {
        App.Main?.Settings.FlushPendingConfig();
        base.OnStop();
    }

    protected override void OnDestroy()
    {
        if (App.Main is { } main) main.PropertyChanged -= OnMainPropertyChanged;
        if (Instance == this)
        {
            Instance = null;
            if (IsFinishing)
            {
                CompleteNetworkRequest(false);
                foreach (var complete in Pending.Values.ToArray()) complete(null);
                Pending.Clear();
            }
        }
        base.OnDestroy();
    }

    
    internal static async Task<bool> EnsureNetworkAccessAsync(NetworkProfile profile)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(37)) return true;
        if (Instance?.CheckSelfPermission(LocalNetworkPermission) == Permission.Granted) return true;
        if (!await LocalNetworkAccess.RequiresPermissionAsync(profile)) return true;
        if (Instance is not { } activity || activity.IsFinishing) return false;
        if (activity.CheckSelfPermission(LocalNetworkPermission) == Permission.Granted) return true;
        if (_networkRequest is { } pending) return await pending.Task;

        var request = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _networkRequest = request;
        try
        {
            activity.RequestPermissions([LocalNetworkPermission], RequestCodes.LocalNetwork);
        }
        catch
        {
            CompleteNetworkRequest(false);
            throw;
        }
        return await request.Task;
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode == RequestCodes.LocalNetwork)
            CompleteNetworkRequest(grantResults.Length > 0 && grantResults[0] == Permission.Granted);
    }

    private static void CompleteNetworkRequest(bool granted)
    {
        var request = _networkRequest;
        _networkRequest = null;
        request?.TrySetResult(granted);
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (Pending.Remove(requestCode, out var cb))
            cb(resultCode == Result.Ok ? data : null);
    }

    
    
    public Task<Intent?> StartForResultAsync(Intent intent, int requestCode)
    {
        var tcs = new TaskCompletionSource<Intent?>(TaskCreationOptions.RunContinuationsAsynchronously);
        
        if (Pending.TryGetValue(requestCode, out var stale))
        {
            Pending.Remove(requestCode);
            stale(null);
        }
        Pending[requestCode] = data => tcs.TrySetResult(data);
        RunOnUiThread(() =>
        {
            try { StartActivityForResult(intent, requestCode); }
            catch (Exception ex)
            {
                Pending.Remove(requestCode);
                tcs.TrySetException(ex);
            }
        });
        return tcs.Task;
    }

    
    private sealed class DrawerBackCallback : AndroidX.Activity.OnBackPressedCallback
    {
        public DrawerBackCallback() : base(false) { }

        public override void HandleOnBackPressed()
        {
            var main = App.Main;
            if (main is null) return;
            if (main.DrawerOpen)
                main.CloseDrawerCommand.Execute(null);
            else if (main.SelectedPage != 0)
                main.NavigateCommand.Execute(0); 
        }
    }
}
