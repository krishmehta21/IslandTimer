using IslandDesk.App.Helpers;
using IslandDesk.Core.Events;
using IslandDesk.Core.Settings;
using IslandDesk.Core.Theming;
using IslandDesk.Platform.Windows;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Windows.Media.Core;
using Windows.Media.Playback;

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
    private readonly List<(Ellipse Star, double BaseOpacity, double Speed, double Offset)> _stars = [];
    private MediaPlayer? _videoPlayer;
    private string _loadedVideoPath = "";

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
            DisposeVideoPlayer();
            foreach (var sub in _subscriptions)
            {
                sub.Dispose();
            }
            _subscriptions.Clear();
        };

        InitializeStarField();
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
        var ambient = Math.Clamp(wp.AmbientIntensity, 0.0, 1.0);
        var blur = Math.Clamp(wp.BlurAmount, 0.0, 1.0);
        BlurOverlay.Visibility = blur > 0.005 ? Visibility.Visible : Visibility.Collapsed;
        BlurOverlay.Opacity = blur;
        TintOverlay.Opacity = Math.Clamp(wp.TintStrength, 0.0, 0.85);
        DimOverlay.Opacity = Math.Clamp(wp.DimAmount, 0.0, 0.90);

        AuroraCanvas.Visibility = Visibility.Collapsed;
        CloudDriftCanvas.Visibility = Visibility.Collapsed;
        GradientWavesCanvas.Visibility = Visibility.Collapsed;
        StarParticlesCanvas.Visibility = Visibility.Collapsed;
        CustomWallpaperImage.Visibility = Visibility.Collapsed;
        CustomWallpaperVideo.Visibility = Visibility.Collapsed;

        switch (wp.Mode)
        {
            case WallpaperMode.SolidGray:
                WallpaperRoot.Background = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(0xFF, 0x24, 0x24, 0x2C));
                StopVideoPlayback();
                break;

            case WallpaperMode.OledBlack:
                WallpaperRoot.Background = new SolidColorBrush(Colors.Black);
                StopVideoPlayback();
                break;

            case WallpaperMode.CustomImage when !string.IsNullOrWhiteSpace(wp.CustomImagePath) && File.Exists(wp.CustomImagePath):
                WallpaperRoot.Background = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(0xFF, 0x08, 0x07, 0x0D));
                CustomWallpaperImage.Source = new BitmapImage(new Uri(wp.CustomImagePath));
                CustomWallpaperImage.Opacity = Math.Max(0.25, ambient);
                CustomWallpaperImage.Visibility = Visibility.Visible;
                StopVideoPlayback();
                break;

            case WallpaperMode.CustomVideo when !string.IsNullOrWhiteSpace(wp.CustomVideoPath) && File.Exists(wp.CustomVideoPath):
                WallpaperRoot.Background = new SolidColorBrush(Colors.Black);
                CustomWallpaperVideo.Opacity = Math.Max(0.25, ambient);
                CustomWallpaperVideo.Visibility = Visibility.Visible;
                EnsureVideoPlayer(wp.CustomVideoPath);
                break;

            case WallpaperMode.CloudDrift:
                WallpaperRoot.Background = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(0xFF, 0x0E, 0x1B, 0x30));
                CloudDriftCanvas.Opacity = ambient;
                CloudDriftCanvas.Visibility = Visibility.Visible;
                StopVideoPlayback();
                break;

            case WallpaperMode.GradientWaves:
                WallpaperRoot.Background = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(0xFF, 0x11, 0x0D, 0x22));
                GradientWavesCanvas.Opacity = ambient;
                GradientWavesCanvas.Visibility = Visibility.Visible;
                StopVideoPlayback();
                break;

            case WallpaperMode.StarParticles:
                WallpaperRoot.Background = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(0xFF, 0x05, 0x07, 0x0E));
                StarParticlesCanvas.Opacity = ambient;
                StarParticlesCanvas.Visibility = Visibility.Visible;
                StopVideoPlayback();
                break;

            default:
                WallpaperRoot.Background = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(0xFF, 0x08, 0x07, 0x0D));
                AuroraCanvas.Opacity = ambient;
                AuroraCanvas.Visibility = Visibility.Visible;
                StopVideoPlayback();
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

        var shouldAnimate = !motionOff &&
                            !_isFullscreenPaused &&
                            !_isSystemPaused &&
                            !isBatterySaver;

        if (isAnimatedMode && shouldAnimate)
        {
            if (!_auroraTimer.IsEnabled) _auroraTimer.Start();
        }
        else
        {
            _auroraTimer.Stop();
        }

        if (wp.Mode == WallpaperMode.CustomVideo && _videoPlayer is not null)
        {
            if (shouldAnimate)
            {
                _videoPlayer.Play();
            }
            else
            {
                _videoPlayer.Pause();
            }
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

        switch (_settingsService.Current.Wallpaper.Mode)
        {
            case WallpaperMode.CloudDrift:
                Cloud1Transform.X = ((_phase * 55) % (w + 960)) - 480;
                Cloud2Transform.X = (((_phase * 36) + 600) % (w + 1120)) - 560;
                Cloud3Transform.X = (((_phase * 42) + 1200) % (w + 900)) - 450;
                Cloud1Transform.Y = h * 0.14 + Math.Sin(_phase * 0.4) * 18;
                Cloud2Transform.Y = h * 0.38 + Math.Cos(_phase * 0.35) * 22;
                Cloud3Transform.Y = h * 0.24 + Math.Sin(_phase * 0.5 + 1.2) * 16;
                break;

            case WallpaperMode.GradientWaves:
                Wave1Transform.X = Math.Sin(_phase * 0.8) * 140;
                Wave1Transform.Y = Math.Cos(_phase * 0.6) * 26;
                Wave2Transform.X = Math.Cos(_phase * 0.7) * 180;
                Wave2Transform.Y = Math.Sin(_phase * 0.5) * 30;
                Wave3Transform.X = Math.Sin(_phase * 0.55 + 1.1) * 120;
                Wave3Transform.Y = Math.Cos(_phase * 0.45) * 22;
                break;

            case WallpaperMode.StarParticles:
                foreach (var star in _stars)
                {
                    var twinkle = 0.45 + 0.55 * Math.Sin(_phase * star.Speed + star.Offset);
                    star.Star.Opacity = star.BaseOpacity * twinkle;
                }
                break;

            default:
                Blob1Transform.X = w * 0.12 + Math.Sin(_phase) * 90;
                Blob1Transform.Y = h * 0.08 + Math.Cos(_phase * 0.8) * 60;

                Blob2Transform.X = w * 0.48 + Math.Cos(_phase * 0.7) * 110;
                Blob2Transform.Y = h * 0.22 + Math.Sin(_phase * 0.9) * 75;

                Blob3Transform.X = w * 0.26 + Math.Sin(_phase * 0.6 + 1.5) * 95;
                Blob3Transform.Y = h * 0.42 + Math.Cos(_phase * 0.5 + 1.0) * 65;
                break;
        }
    }

    private void InitializeStarField()
    {
        if (_stars.Count > 0) return;
        var rng = new Random(4207);
        for (var i = 0; i < 64; i++)
        {
            var size = rng.NextDouble() * 2.8 + 1.2;
            var baseOpacity = rng.NextDouble() * 0.55 + 0.35;
            var star = new Ellipse
            {
                Width = size,
                Height = size,
                Fill = new SolidColorBrush(i % 5 == 0
                    ? Microsoft.UI.ColorHelper.FromArgb(0xFF, 0xB8, 0xD4, 0xFF)
                    : Microsoft.UI.ColorHelper.FromArgb(0xFF, 0xF5, 0xF3, 0xFF)),
                Opacity = baseOpacity
            };
            Canvas.SetLeft(star, rng.NextDouble() * 2400);
            Canvas.SetTop(star, rng.NextDouble() * 1350);
            StarParticlesCanvas.Children.Add(star);
            _stars.Add((star, baseOpacity, rng.NextDouble() * 2.4 + 0.8, rng.NextDouble() * Math.PI * 2));
        }
    }

    private void EnsureVideoPlayer(string path)
    {
        if (_videoPlayer is not null && string.Equals(_loadedVideoPath, path, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        DisposeVideoPlayer();
        _videoPlayer = new MediaPlayer
        {
            IsLoopingEnabled = true,
            IsMuted = true,
            Source = MediaSource.CreateFromUri(new Uri(path))
        };
        _videoPlayer.MediaFailed += (_, _) =>
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                DisposeVideoPlayer();
                CustomWallpaperVideo.Visibility = Visibility.Collapsed;
                AuroraCanvas.Visibility = Visibility.Visible;
                AuroraCanvas.Opacity = Math.Clamp(_settingsService.Current.Wallpaper.AmbientIntensity, 0.0, 1.0);
            });
        };
        _loadedVideoPath = path;
        CustomWallpaperVideo.SetMediaPlayer(_videoPlayer);
    }

    private void StopVideoPlayback()
    {
        _videoPlayer?.Pause();
    }

    private void DisposeVideoPlayer()
    {
        if (_videoPlayer is null) return;
        CustomWallpaperVideo.SetMediaPlayer(null);
        _videoPlayer.Pause();
        _videoPlayer.Dispose();
        _videoPlayer = null;
        _loadedVideoPath = "";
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
