using IslandDesk.App.Helpers;
using IslandDesk.Core.Events;
using IslandDesk.Core.Settings;
using IslandDesk.Core.Theming;
using IslandDesk.Platform.Windows;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace IslandDesk.App;

public sealed partial class WallpaperWindow : Window
{
    private readonly ISettingsService _settingsService;
    private readonly IThemeService _themeService;
    private readonly WindowInteropService _windowInterop;
    private readonly BatteryService _batteryService;
    private readonly AppWindow _appWindow;
    private readonly IntPtr _hwnd;
    private readonly DispatcherTimer _auroraTimer;
    private readonly DispatcherTimer _pixelShiftTimer;
    private readonly List<IDisposable> _subscriptions = [];

    private double _phase;
    private int _shiftStep;
    private bool _isFullscreenPaused;
    private bool _isSystemPaused;
    private double _canvasWidth = 1920;
    private double _canvasHeight = 1080;

    public WallpaperWindow(
        ISettingsService settingsService,
        IThemeService themeService,
        WindowInteropService windowInterop,
        BatteryService batteryService,
        IEventBus eventBus)
    {
        _settingsService = settingsService;
        _themeService = themeService;
        _windowInterop = windowInterop;
        _batteryService = batteryService;

        InitializeComponent();

        _hwnd = WindowHelper.GetHwnd(this);
        _appWindow = WindowHelper.GetAppWindow(this);
        WindowHelper.ConfigureBorderless(_appWindow);
        WindowHelper.StripWin32Frame(_hwnd);

        var monitors = _windowInterop.GetAllMonitors();
        var mon = monitors.Count > 0 ? monitors[0] : new MonitorBounds("DISPLAY1", 0, 0, 1920, 1080, 96);
        _canvasWidth = mon.Width;
        _canvasHeight = mon.Height;

        _windowInterop.AttachToDesktopWorkerW(_hwnd, mon.Width, mon.Height);

        _auroraTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _auroraTimer.Tick += OnAuroraTick;

        _pixelShiftTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
        _pixelShiftTimer.Tick += OnPixelShiftTick;

        _subscriptions.Add(eventBus.Subscribe<SettingsChangedEvent>(_ => DispatcherQueue.TryEnqueue(ApplyWallpaperSettings)));
        _subscriptions.Add(eventBus.Subscribe<ThemeChangedEvent>(_ => DispatcherQueue.TryEnqueue(UpdateAnimationState)));
        _subscriptions.Add(eventBus.Subscribe<FullscreenStateChangedEvent>(evt => DispatcherQueue.TryEnqueue(() =>
        {
            _isFullscreenPaused = evt.IsFullscreen;
            UpdateAnimationState();
        })));

        Closed += (_, _) =>
        {
            _auroraTimer.Stop();
            _pixelShiftTimer.Stop();
            foreach (var sub in _subscriptions)
            {
                sub.Dispose();
            }
            _subscriptions.Clear();
        };

        ApplyWallpaperSettings();
    }

    public void SyncZOrder(IntPtr canvasHwnd, bool isDesktopForeground)
    {
        // Always place Wallpaper strictly below DesktopCanvas regardless of foreground state
        // so Wallpaper can never jump in front of the Island pill or pinned widgets.
        _windowInterop.PlaceBelowWindow(_hwnd, canvasHwnd);
    }

    public void HandleDisplayChanged()
    {
        var monitors = _windowInterop.GetAllMonitors();
        var mon = monitors.Count > 0 ? monitors[0] : new MonitorBounds("DISPLAY1", 0, 0, 1920, 1080, 96);
        _canvasWidth = mon.Width;
        _canvasHeight = mon.Height;
        _windowInterop.AttachToDesktopWorkerW(_hwnd, mon.Width, mon.Height);
        WindowHelper.StripWin32Frame(_hwnd);
    }

    public void SetSystemPaused(bool paused)
    {
        _isSystemPaused = paused;
        UpdateAnimationState();
    }

    private void ApplyWallpaperSettings()
    {
        var wp = _settingsService.Current.Wallpaper;

        switch (wp.Mode)
        {
            case WallpaperMode.SolidGray:
                WallpaperRoot.Background = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(0xFF, 0x24, 0x24, 0x2C));
                AuroraCanvas.Visibility = Visibility.Collapsed;
                CustomWallpaperImage.Visibility = Visibility.Collapsed;
                break;

            case WallpaperMode.OledBlack:
                WallpaperRoot.Background = new SolidColorBrush(Colors.Black);
                AuroraCanvas.Visibility = Visibility.Collapsed;
                CustomWallpaperImage.Visibility = Visibility.Collapsed;
                break;

            case WallpaperMode.CustomImage when !string.IsNullOrWhiteSpace(wp.CustomImagePath) && File.Exists(wp.CustomImagePath):
                WallpaperRoot.Background = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(0xFF, 0x08, 0x07, 0x0D));
                AuroraCanvas.Visibility = Visibility.Collapsed;
                CustomWallpaperImage.Source = new BitmapImage(new Uri(wp.CustomImagePath));
                CustomWallpaperImage.Visibility = Visibility.Visible;
                break;

            case WallpaperMode.CloudDrift:
                WallpaperRoot.Background = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(0xFF, 0x10, 0x17, 0x28));
                AuroraCanvas.Visibility = Visibility.Visible;
                AuroraCanvas.Opacity = 0.78;
                CustomWallpaperImage.Visibility = Visibility.Collapsed;
                break;

            case WallpaperMode.GradientWaves:
                WallpaperRoot.Background = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(0xFF, 0x12, 0x0E, 0x20));
                AuroraCanvas.Visibility = Visibility.Visible;
                AuroraCanvas.Opacity = 0.92;
                CustomWallpaperImage.Visibility = Visibility.Collapsed;
                break;

            case WallpaperMode.StarParticles:
                WallpaperRoot.Background = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(0xFF, 0x07, 0x08, 0x12));
                AuroraCanvas.Visibility = Visibility.Visible;
                AuroraCanvas.Opacity = 0.55;
                CustomWallpaperImage.Visibility = Visibility.Collapsed;
                break;

            default:
                WallpaperRoot.Background = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(0xFF, 0x08, 0x07, 0x0D));
                AuroraCanvas.Visibility = Visibility.Visible;
                AuroraCanvas.Opacity = 1.0;
                CustomWallpaperImage.Visibility = Visibility.Collapsed;
                break;
        }

        if (wp.EnablePixelShift)
        {
            if (!_pixelShiftTimer.IsEnabled) _pixelShiftTimer.Start();
        }
        else
        {
            _pixelShiftTimer.Stop();
            PixelShiftTransform.X = 0;
            PixelShiftTransform.Y = 0;
        }

        UpdateAnimationState();
    }

    private void UpdateAnimationState()
    {
        var wp = _settingsService.Current.Wallpaper;
        var motionOff = _themeService.CurrentTokens.FastMotion == TimeSpan.Zero;
        var (_, _, isBatterySaver, _, _) = _batteryService.GetStatus();

        var isAnimatedMode = wp.Mode is WallpaperMode.AuroraSilk
            or WallpaperMode.CloudDrift
            or WallpaperMode.GradientWaves
            or WallpaperMode.StarParticles;

        var shouldAnimate = isAnimatedMode &&
                            !motionOff &&
                            !_isFullscreenPaused &&
                            !_isSystemPaused &&
                            !isBatterySaver;

        if (shouldAnimate)
        {
            if (!_auroraTimer.IsEnabled) _auroraTimer.Start();
        }
        else
        {
            _auroraTimer.Stop();
        }

        if (wp.EnablePixelShift && !_isFullscreenPaused && !_isSystemPaused)
        {
            if (!_pixelShiftTimer.IsEnabled) _pixelShiftTimer.Start();
        }
        else
        {
            _pixelShiftTimer.Stop();
        }
    }

    private void OnAuroraTick(object? sender, object e)
    {
        var speed = _settingsService.Current.Theme.Motion switch
        {
            MotionLevel.Calm => 0.008,
            MotionLevel.Lively => 0.022,
            _ => 0.014
        };
        _phase += speed;

        var scale = WindowHelper.GetDpiScale(_hwnd);
        var w = _canvasWidth / scale;
        var h = _canvasHeight / scale;

        Blob1Transform.X = w * 0.12 + Math.Sin(_phase) * 90;
        Blob1Transform.Y = h * 0.08 + Math.Cos(_phase * 0.8) * 60;

        Blob2Transform.X = w * 0.48 + Math.Cos(_phase * 0.7) * 110;
        Blob2Transform.Y = h * 0.22 + Math.Sin(_phase * 0.9) * 75;

        Blob3Transform.X = w * 0.26 + Math.Sin(_phase * 0.6 + 1.5) * 95;
        Blob3Transform.Y = h * 0.42 + Math.Cos(_phase * 0.5 + 1.0) * 65;
    }

    private void OnPixelShiftTick(object? sender, object e)
    {
        if (!_settingsService.Current.Wallpaper.EnablePixelShift) return;
        _shiftStep = (_shiftStep + 1) % 4;
        var (dx, dy) = _shiftStep switch
        {
            1 => (1.5, 0.0),
            2 => (1.5, 1.5),
            3 => (0.0, 1.5),
            _ => (0.0, 0.0)
        };
        PixelShiftTransform.X = dx;
        PixelShiftTransform.Y = dy;
    }
}
