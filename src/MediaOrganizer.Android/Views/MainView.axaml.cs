using System.ComponentModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;
using MediaOrganizer.Android.ViewModels;


using Button = Avalonia.Controls.Button;

namespace MediaOrganizer.Android.Views;






public partial class MainView : UserControl
{
    
    private const double EdgeSlop = 24;
    
    private const double EdgeSwipeThreshold = 60;
    
    private const double MaxVerticalInset = 48;

    private IInsetsManager? _insetsManager;
    private DispatcherTimer? _toastTimer;
    private Point? _edgePress;
    private MainViewModel? _vm;

    public MainView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => BindViewModel();

        
        Root.AddHandler(PointerPressedEvent, OnRootPointerPressed, RoutingStrategies.Tunnel);
        Root.AddHandler(PointerMovedEvent, OnRootPointerMoved, RoutingStrategies.Tunnel);
        Root.AddHandler(PointerReleasedEvent, OnRootPointerReleased, RoutingStrategies.Tunnel);
    }

    private void BindViewModel()
    {
        if (ReferenceEquals(_vm, DataContext)) return;
        if (_vm is not null) _vm.PropertyChanged -= OnVmPropertyChanged;
        _vm = DataContext as MainViewModel;
        if (_vm is null) return;
        _vm.PropertyChanged += OnVmPropertyChanged;
        UpdatePages(_vm.SelectedPage);
        UpdateBadge(_vm.FailedBadge);
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SelectedPage) && _vm is { } vm)
            UpdatePages(vm.SelectedPage);
        else if (e.PropertyName == nameof(MainViewModel.FailedBadge) && _vm is { } badgeVm)
            UpdateBadge(badgeVm.FailedBadge);
        else if (e.PropertyName is nameof(MainViewModel.StatusText) or nameof(MainViewModel.IsBusy))
            UpdateToast();
    }

    

    private void UpdatePages(int page)
    {
        ShowPage(PageWorkbench, page == 0);
        ShowPage(PageFailed, page == 1);
        ShowPage(PageReport, page == 2);
        ShowPage(PageSettings, page == 3);
        UpdateNavSelection(page);
    }

    
    private void UpdateNavSelection(int page)
    {
        Button[] navs = [Nav0, Nav1, Nav2, Nav3];
        for (var i = 0; i < navs.Length; i++)
        {
            if (i == page) navs[i].Classes.Add("selected");
            else navs[i].Classes.Remove("selected");
        }
    }

    
    private void UpdateBadge(int count)
    {
        NavBadge.IsVisible = count > 0;
        NavBadgeText.Text = count.ToString();
    }

    private static void ShowPage(ContentControl page, bool visible)
    {
        if (page.IsVisible == visible) return;
        page.IsVisible = visible;
        if (!visible) return;
        
        
        var fadeIn = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(150),
            Children =
            {
                new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(Visual.OpacityProperty, 0d) } },
                new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(Visual.OpacityProperty, 1d) } }
            }
        };
        _ = fadeIn.RunAsync(page);
    }

    

    private void UpdateToast()
    {
        var vm = _vm;
        if (vm is null) return;
        
        if (vm.IsBusy || string.IsNullOrEmpty(vm.StatusText))
        {
            HideToast();
            return;
        }
        ToastText.Text = vm.StatusText;
        Toast.Opacity = 1;
        if (_toastTimer is null)
        {
            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.5) };
            _toastTimer.Tick += (_, _) => HideToast();
        }
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void HideToast()
    {
        Toast.Opacity = 0;
        _toastTimer?.Stop();
    }

    

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        var topLevel = TopLevel.GetTopLevel(this);
        var insets = topLevel?.InsetsManager;
        if (topLevel is null || insets is null) return;
        
        
        TopLevel.SetAutoSafeAreaPadding(topLevel, false);
        insets.SafeAreaChanged += OnSafeAreaChanged;
        _insetsManager = insets;
        ApplyInsets(insets.SafeAreaPadding);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_insetsManager is not null)
        {
            _insetsManager.SafeAreaChanged -= OnSafeAreaChanged;
            _insetsManager = null;
        }
        base.OnDetachedFromVisualTree(e);
    }

    private void OnSafeAreaChanged(object? sender, SafeAreaChangedArgs e) => ApplyInsets(e.SafeAreaPadding);

    private void ApplyInsets(Thickness inset)
    {
        
        
        
        
        
        
        var bottom = Math.Clamp(inset.Bottom, 0, MaxVerticalInset);
        AppBar.MinHeight = 56;
        AppBar.Padding = new Thickness(inset.Left, 0, inset.Right, 0);
        
        PageHost.Margin = new Thickness(inset.Left, 0, inset.Right, bottom);
        Toast.Margin = new Thickness(inset.Left, 0, inset.Right, bottom + 24);
    }

    

    private void OnRootPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_vm is { DrawerOpen: false })
        {
            var pos = e.GetPosition(Root);
            if (pos.X <= EdgeSlop) _edgePress = pos;
        }
    }

    private void OnRootPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_edgePress is not { } start)
            return;
        if (_vm is not { } vm || vm.DrawerOpen)
        {
            _edgePress = null;
            return;
        }
        var pos = e.GetPosition(Root);
        var dx = pos.X - start.X;
        var dy = pos.Y - start.Y;
        if (dx > EdgeSwipeThreshold && Math.Abs(dx) > Math.Abs(dy))
        {
            _edgePress = null;
            vm.ToggleDrawerCommand.Execute(null);
        }
    }

    private void OnRootPointerReleased(object? sender, PointerReleasedEventArgs e)
        => _edgePress = null;

    private void OnOverlayTapped(object? sender, RoutedEventArgs e)
        => (DataContext as MainViewModel)?.CloseDrawerCommand.Execute(null);

    
    private void OnNavClicked(object? sender, RoutedEventArgs e)
    {
        if (_vm is null || sender is not Button { Tag: string tag } || !int.TryParse(tag, out var page)) return;
        _vm.SelectedPage = page;
        
        _vm.DrawerOpen = false;
    }
}
