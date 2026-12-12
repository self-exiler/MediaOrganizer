using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Android.Widget;
using AndroidX.Camera.Core;
using AndroidX.Camera.Lifecycle;
using AndroidX.Camera.View;
using AndroidX.Core.Content;
using Java.Lang;
using Java.Util.Concurrent;

namespace MediaOrganizer.Android.Platforms;







[Activity(
    Label = "扫码",
    Theme = "@style/MyTheme.NoActionBar",
    ScreenOrientation = ScreenOrientation.Portrait,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode
        | ConfigChanges.KeyboardHidden | ConfigChanges.SmallestScreenSize)]
public class ScanActivity : AndroidX.AppCompat.App.AppCompatActivity
{
    public const string ExtraText = "text";

    private const int CameraPermissionRequest = 1;

    private static readonly string HintText = "对准 ShareDesk 共享二维码";

    private PreviewView? _previewView;
    private TextView? _hint;
    private Button? _torchButton;
    private ProcessCameraProvider? _provider;
    private AndroidX.Camera.Core.ICamera? _camera;
    private IExecutorService? _analyzerExecutor;
    private bool _torchOn;
    private bool _finished;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        
        
        
        var root = new FrameLayout(this) { };
        _previewView = new PreviewView(this) { LayoutParameters = new MatchParentParams() };
        root.AddView(_previewView);

        _hint = new TextView(this)
        {
            Text = HintText,
            TextSize = 16,
            Gravity = GravityFlags.Center,
            LayoutParameters = new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, GravityFlags.Bottom)
        };
        _hint.SetTextColor(Color.White);
        
        _hint.SetBackgroundColor(new Color(unchecked((int)0x66000000)));
        _hint.SetPadding(0, 24, 0, 40);
        root.AddView(_hint);

        var topBar = new LinearLayout(this)
        {
            Orientation = Orientation.Horizontal,
            LayoutParameters = new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, GravityFlags.Top)
        };
        _torchButton = new Button(this) { Text = "手电筒", TextSize = 14 };
        _torchButton.Click += (_, _) => ToggleTorch();
        topBar.AddView(_torchButton);
        var cancelButton = new Button(this) { Text = "取消", TextSize = 14 };
        cancelButton.Click += (_, _) => Finish();
        topBar.AddView(cancelButton);
        root.AddView(topBar);

        SetContentView(root);

        
        
        AndroidX.Core.View.ViewCompat.SetOnApplyWindowInsetsListener(
            root, new SystemBarsInsetsListener(bar =>
            {
                topBar.SetPadding(0, bar.Top, 0, 0);
                _hint!.SetPadding(0, 24, 0, 40 + bar.Bottom);
            }));

        if (CheckSelfPermission(global::Android.Manifest.Permission.Camera) == Permission.Granted)
            StartCamera();
        else
            RequestPermissions([global::Android.Manifest.Permission.Camera], CameraPermissionRequest);
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode != CameraPermissionRequest) return;

        if (grantResults.Length > 0 && grantResults[0] == Permission.Granted)
        {
            StartCamera();
        }
        else
        {
            
            _hint!.Text = "需要相机权限才能扫码，请在系统设置中授权后重试";
            _torchButton!.Enabled = false;
            new Handler(Looper.MainLooper!).PostDelayed(Finish, 2500);
        }
    }

    private void StartCamera()
    {
        _analyzerExecutor = Executors.NewSingleThreadExecutor();
        var future = ProcessCameraProvider.GetInstance(this);
        future.AddListener(new Runnable(() =>
        {
            try
            {
                _provider = (ProcessCameraProvider)future.Get()!;
                var preview = new Preview.Builder().Build()!;
                preview.SetSurfaceProvider(ContextCompat.GetMainExecutor(this), _previewView!.SurfaceProvider);

                
                
                
                
                
                
                var analysisBuilder = new ImageAnalysis.Builder()!;
                analysisBuilder.SetBackpressureStrategy(ImageAnalysis.StrategyKeepOnlyLatest);
                analysisBuilder.SetOutputImageFormat(ImageAnalysis.OutputImageFormatYuv420888);
                var resSelectorBuilder = new AndroidX.Camera.Core.ResolutionSelector.ResolutionSelector.Builder()!;
                resSelectorBuilder.SetResolutionStrategy(
                    new AndroidX.Camera.Core.ResolutionSelector.ResolutionStrategy(
                        new global::Android.Util.Size(1280, 960),
                        AndroidX.Camera.Core.ResolutionSelector.ResolutionStrategy.FallbackRuleClosestHigherThenLower)!);
                analysisBuilder.SetResolutionSelector(resSelectorBuilder.Build()!);
                var analysis = analysisBuilder.Build()!;
                analysis.SetAnalyzer(_analyzerExecutor!, new QrFrameAnalyzer(text => Complete(text)));

                var selectorBuilder = new CameraSelector.Builder()!;
                selectorBuilder.RequireLensFacing(CameraSelector.LensFacingBack);
                var selector = selectorBuilder.Build()!;
                _camera = _provider.BindToLifecycle(this, selector!, preview, analysis);
            }
            catch (System.Exception ex)
            {
                
                System.Diagnostics.Debug.WriteLine($"[ScanActivity] camera start failed: {ex.Message}");
                RunOnUiThread(() =>
                {
                    _hint!.Text = "相机启动失败，可改用「从相册识别」";
                    _torchButton!.Enabled = false;
                    new Handler(Looper.MainLooper!).PostDelayed(Finish, 2500);
                });
            }
        }), ContextCompat.GetMainExecutor(this));
    }

    private void ToggleTorch()
    {
        if (_camera is null) return;
        _torchOn = !_torchOn;
        _camera.CameraControl!.EnableTorch(_torchOn);
        _torchButton!.Text = _torchOn ? "关灯" : "手电筒";
    }

    private void Complete(string text)
    {
        
        RunOnUiThread(() =>
        {
            if (_finished) return;
            _finished = true;
            SetResult(Result.Ok, new Intent().PutExtra(ExtraText, text));
            Finish();
        });
    }

    protected override void OnDestroy()
    {
        _analyzerExecutor?.Shutdown();
        _analyzerExecutor = null;
        _camera = null;
        _provider = null;
        base.OnDestroy();
    }

    
    private sealed class MatchParentParams : FrameLayout.LayoutParams
    {
        public MatchParentParams() : base(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent) { }
    }

    
    private sealed class SystemBarsInsetsListener(Action<AndroidX.Core.Graphics.Insets> apply)
        : Java.Lang.Object, AndroidX.Core.View.IOnApplyWindowInsetsListener
    {
        public AndroidX.Core.View.WindowInsetsCompat? OnApplyWindowInsets(View? v, AndroidX.Core.View.WindowInsetsCompat? insets)
        {
            var bar = insets?.GetInsets(WindowInsetsCompatType.SystemBars());
            if (bar is not null) apply(bar);
            return insets;
        }

        
        private static class WindowInsetsCompatType
        {
            public static int SystemBars() => AndroidX.Core.View.WindowInsetsCompat.Type.SystemBars();
        }
    }
}
