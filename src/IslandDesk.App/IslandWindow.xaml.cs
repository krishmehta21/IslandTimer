using IslandDesk.App.Helpers;
using IslandDesk.Core.Events;
using IslandDesk.Core.Readings;
using IslandDesk.Core.Settings;
using IslandDesk.Platform.Windows;
using IslandDesk.Theming;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace IslandDesk.App;

public sealed partial class IslandWindow : Window
{
    private readonly IReadingScheduler _scheduler;
    private readonly ISettingsService _settingsService;
    private readonly IEventBus _eventBus;
    private readonly WindowInteropService _windowInterop;
    private readonly MediaSessionService _mediaSessionService;
    private readonly AudioService _audioService;
    private readonly AppShellController _shell;
    private readonly GlassBackdropHelper _backdrop = new();
    private readonly AppWindow _appWindow;
    private readonly IntPtr _hwnd;
    private readonly IDisposable _foregroundHook;
    private readonly DispatcherTimer _eqTimer;
    private readonly Random _rng = new();

    private bool _manualHidden;
    private bool _fullscreenHidden;
    private bool _isPlaying;
    private bool _isExpanded;
    private double _pillHeightDip = 38;
    private bool _updatingVolumeSlider;

    public IslandWindow(
        IReadingScheduler scheduler,
        ISettingsService settingsService,
        IEventBus eventBus,
        WindowInteropService windowInterop,
        MediaSessionService mediaSessionService,
        AudioService audioService,
        AppShellController shell)
    {
        _scheduler = scheduler;
        _settingsService = settingsService;
        _eventBus = eventBus;
        _windowInterop = windowInterop;
        _mediaSessionService = mediaSessionService;
        _audioService = audioService;
        _shell = shell;

        InitializeComponent();

        _hwnd = WindowHelper.GetHwnd(this);
        _appWindow = WindowHelper.GetAppWindow(this);
        WindowHelper.ConfigureBorderless(_appWindow);
        WindowHelper.ApplyDwmNoRoundCorners(_hwnd);

        var settings = _settingsService.Current;
        var tint = string.Equals(settings.Theme.ThemeId, "oled-black", StringComparison.OrdinalIgnoreCase)
            ? "#000000"
            : "#17141D";
        _backdrop.TryAttach(this, tint);

        _windowInterop.ConfigureOverlayWindow(
            _hwnd,
            alwaysOnTop: false,
            toolWindow: true,
            noActivate: false,
            excludeFromCapture: settings.General.ExcludeFromCapture);

        _foregroundHook = _windowInterop.SubscribeForegroundChanged(_ =>
            DispatcherQueue.TryEnqueue(HandleForegroundChanged));

        _eqTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
        _eqTimer.Tick += OnEqualizerTick;

        _eventBus.Subscribe<ReadingUpdatedEvent>(_ => DispatcherQueue.TryEnqueue(RefreshReadings));
        _eventBus.Subscribe<MediaChangedEvent>(evt => DispatcherQueue.TryEnqueue(() => ApplyMediaState(evt)));
        _eventBus.Subscribe<VolumeChangedEvent>(evt => DispatcherQueue.TryEnqueue(() => ApplyVolumeState(evt)));
        _eventBus.Subscribe<TaskDueEvent>(evt => DispatcherQueue.TryEnqueue(() => ShowTaskDueAlert(evt)));
        _eventBus.Subscribe<SettingsChangedEvent>(_ => DispatcherQueue.TryEnqueue(ApplySettings));
        _eventBus.Subscribe<ThemeChangedEvent>(evt => DispatcherQueue.TryEnqueue(() =>
        {
            var t = string.Equals(evt.Theme.ThemeId, "oled-black", StringComparison.OrdinalIgnoreCase)
                ? "#000000"
                : "#17141D";
            _backdrop.UpdateTint(t);
        }));

        Closed += (_, _) =>
        {
            _foregroundHook.Dispose();
            _eqTimer.Stop();
            _backdrop.Dispose();
        };

        Activated += (_, args) =>
        {
            if (args.WindowActivationState == WindowActivationState.Deactivated && _isExpanded)
            {
                CollapseQuickCard();
            }
        };

        ApplySettings();
        RefreshReadings();
    }

    public void ToggleManualVisibility()
    {
        _manualHidden = !_manualHidden;
        UpdateVisibility();
    }

    private void ApplySettings()
    {
        var settings = _settingsService.Current;
        var height = settings.Island.Size switch
        {
            IslandSize.Compact => 34,
            IslandSize.Large => 44,
            _ => 38
        };

        _pillHeightDip = height;
        PillHeaderGrid.Height = height;
        if (!_isExpanded)
        {
            PillBorder.Height = height;
            PillBorder.CornerRadius = new CornerRadius(height / 2.0);
        }

        _windowInterop.ConfigureOverlayWindow(
            _hwnd,
            alwaysOnTop: false,
            toolWindow: true,
            noActivate: false,
            excludeFromCapture: settings.General.ExcludeFromCapture);

        RefreshReadings();
    }

    private void RefreshReadings()
    {
        var settings = _settingsService.Current.Island;
        var all = _scheduler.GetOrderedReadings()
            .Where(r => r.IsActive && !string.IsNullOrWhiteSpace(r.DisplayText))
            .ToList();

        var orderMap = settings.ReadingsOrder
            .Select((id, idx) => (id, idx))
            .ToDictionary(x => x.id, x => x.idx, StringComparer.OrdinalIgnoreCase);

        var ordered = all
            .OrderBy(r => orderMap.TryGetValue(r.ProviderId, out var idx) ? idx : int.MaxValue)
            .Take(Math.Max(1, settings.MaxVisibleReadings))
            .ToList();

        ReadingsPanel.Children.Clear();
        for (var i = 0; i < ordered.Count; i++)
        {
            var reading = ordered[i];
            var itemPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 5,
                VerticalAlignment = VerticalAlignment.Center
            };

            if (!string.IsNullOrWhiteSpace(reading.IconGlyph))
            {
                itemPanel.Children.Add(new FontIcon
                {
                    Glyph = reading.IconGlyph,
                    FontSize = 12,
                    Foreground = string.Equals(reading.ProviderId, "now-playing", StringComparison.OrdinalIgnoreCase)
                        ? (Brush)Application.Current.Resources["IslandAccentBrush"]
                        : (Brush)Application.Current.Resources["IslandTextSecondaryBrush"]
                });
            }

            var valueText = new TextBlock
            {
                Text = reading.DisplayText,
                FontSize = 12,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = (Brush)Application.Current.Resources["IslandTextPrimaryBrush"],
                VerticalAlignment = VerticalAlignment.Center
            };
            Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(valueText, FontNumeralAlignment.Tabular);
            itemPanel.Children.Add(valueText);

            ReadingsPanel.Children.Add(itemPanel);
        }

        UpdatePillBounds();
    }

    private void UpdatePillBounds()
    {
        double widthDip;
        double heightDip;
        double radiusDip;

        if (_isExpanded)
        {
            widthDip = 340;
            heightDip = 300;
            radiusDip = 22;
            PillBorder.Height = heightDip;
            PillBorder.CornerRadius = new CornerRadius(radiusDip);
        }
        else
        {
            PillBorder.Height = _pillHeightDip;
            PillBorder.CornerRadius = new CornerRadius(_pillHeightDip / 2.0);
            PillBorder.Measure(new Windows.Foundation.Size(1400, 120));
            var desired = PillBorder.DesiredSize;
            widthDip = Math.Clamp(Math.Ceiling(desired.Width) + 12, 180, 760);
            heightDip = _pillHeightDip;
            radiusDip = heightDip / 2.0;
        }

        var width = WindowHelper.ScaleDip(_hwnd, widthDip);
        var height = WindowHelper.ScaleDip(_hwnd, heightDip);
        var radiusPx = WindowHelper.ScaleDip(_hwnd, radiusDip);
        var marginX = WindowHelper.ScaleDip(_hwnd, 16);
        var marginTop = WindowHelper.ScaleDip(_hwnd, 10);
        var marginBottom = WindowHelper.ScaleDip(_hwnd, 14);

        var monitors = _windowInterop.GetAllMonitors();
        var mon = monitors.Count > 0 ? monitors[0] : new MonitorBounds("DISPLAY1", 0, 0, 1920, 1080, 96);

        var (x, y) = _settingsService.Current.Island.Position switch
        {
            IslandPosition.TopLeft => (mon.Left + marginX, mon.Top + marginTop),
            IslandPosition.TopRight => (mon.Left + mon.Width - width - marginX, mon.Top + marginTop),
            IslandPosition.BottomCenter => (mon.Left + (mon.Width - width) / 2, mon.Top + mon.Height - height - marginBottom),
            IslandPosition.LeftSide => (mon.Left + marginX, mon.Top + (mon.Height - height) / 2),
            IslandPosition.RightSide => (mon.Left + mon.Width - width - marginX, mon.Top + (mon.Height - height) / 2),
            _ => (mon.Left + (mon.Width - width) / 2, mon.Top + marginTop)
        };

        _appWindow.MoveAndResize(new RectInt32(x, y, width, height));
        WindowHelper.ApplyPillRegion(_hwnd, width, height, Math.Max(1, radiusPx));
    }

    private void ApplyMediaState(MediaChangedEvent evt)
    {
        _isPlaying = evt.IsPlaying && !string.IsNullOrWhiteSpace(evt.Title);
        FlyoutMediaTitle.Text = string.IsNullOrWhiteSpace(evt.Title) ? "Nothing playing" : evt.Title;
        FlyoutMediaArtist.Text = string.IsNullOrWhiteSpace(evt.Artist) ? "Open media player to start" : evt.Artist;
        FlyoutPlayPauseIcon.Glyph = evt.IsPlaying ? "\uE769" : "\uE768";

        var motionOff = _settingsService.Current.Theme.Motion == MotionLevel.Off;
        EqualizerPanel.Visibility = _isPlaying ? Visibility.Visible : Visibility.Collapsed;

        if (_isPlaying && !motionOff)
        {
            if (!_eqTimer.IsEnabled) _eqTimer.Start();
        }
        else
        {
            _eqTimer.Stop();
        }
    }

    private void ApplyVolumeState(VolumeChangedEvent evt)
    {
        _updatingVolumeSlider = true;
        FlyoutVolumeSlider.Value = evt.VolumePercent;
        _updatingVolumeSlider = false;
        FlyoutVolumeText.Text = evt.IsMuted ? "Mute" : $"{Math.Round(evt.VolumePercent)}%";
        FlyoutVolumeIcon.Glyph = evt.IsMuted ? "\uE74F" : "\uE767";
    }

    private void ShowTaskDueAlert(TaskDueEvent evt)
    {
        TaskAlertText.Text = $"Due: {(evt.Title.Length > 18 ? evt.Title[..17] + "…" : evt.Title)}";
        TaskAlertBadge.Visibility = Visibility.Visible;
        UpdatePillBounds();

        var hideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
        hideTimer.Tick += (_, _) =>
        {
            hideTimer.Stop();
            TaskAlertBadge.Visibility = Visibility.Collapsed;
            UpdatePillBounds();
        };
        hideTimer.Start();
    }

    private void OnEqualizerTick(object? sender, object e)
    {
        EqBar1.Height = _rng.Next(4, 15);
        EqBar2.Height = _rng.Next(6, 17);
        EqBar3.Height = _rng.Next(4, 15);
        EqBar4.Height = _rng.Next(6, 17);
    }

    private void HandleForegroundChanged()
    {
        var shouldHide = _settingsService.Current.Island.StepAsideOnFullscreen &&
                         _windowInterop.IsFullscreenAppActive(_shell.OwnWindowHandles);

        if (shouldHide != _fullscreenHidden)
        {
            _fullscreenHidden = shouldHide;
            _eventBus.Publish(new FullscreenStateChangedEvent(shouldHide));
            UpdateVisibility();
        }

        if (!_manualHidden && !_fullscreenHidden)
        {
            if (_windowInterop.IsDesktopOrOwnWindowForeground(_shell.OwnWindowHandles))
            {
                _windowInterop.BringAboveDesktop(_hwnd);
            }
            else
            {
                _windowInterop.SendToDesktopBottom(_hwnd);
            }
        }
    }

    private void UpdateVisibility()
    {
        if (_manualHidden || _fullscreenHidden)
        {
            _appWindow.Hide();
        }
        else
        {
            _appWindow.Show(false);
        }
    }

    private void PillBorder_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_isExpanded)
        {
            CollapseQuickCard();
            return;
        }

        ExpandQuickCard();
    }

    private void ExpandQuickCard()
    {
        var (vol, muted) = _audioService.GetMasterVolume();
        ApplyVolumeState(new VolumeChangedEvent(vol, muted));

        _isExpanded = true;
        QuickCardPanel.Visibility = Visibility.Visible;
        UpdatePillBounds();
        _appWindow.Show(true);
        WindowHelper.AnimateEntrance(QuickCardPanel, _settingsService.Current.Theme.Motion, 0.96f, -6f);
    }

    private void CollapseQuickCard()
    {
        if (!_isExpanded) return;
        _isExpanded = false;
        QuickCardPanel.Visibility = Visibility.Collapsed;
        UpdatePillBounds();
    }

    private void HubButton_Click(object sender, RoutedEventArgs e)
    {
        CollapseQuickCard();
        _shell.ToggleHub();
    }

    private void OpenHubFromFlyout_Click(object sender, RoutedEventArgs e)
    {
        CollapseQuickCard();
        _shell.ShowHub();
    }

    private void OpenSettingsFromFlyout_Click(object sender, RoutedEventArgs e)
    {
        CollapseQuickCard();
        _shell.ShowSettings();
    }

    private void PrevMedia_Click(object sender, RoutedEventArgs e) => _ = _mediaSessionService.PreviousAsync();
    private void PlayPauseMedia_Click(object sender, RoutedEventArgs e) => _ = _mediaSessionService.TogglePlayPauseAsync();
    private void NextMedia_Click(object sender, RoutedEventArgs e) => _ = _mediaSessionService.NextAsync();
    private void MuteToggle_Click(object sender, RoutedEventArgs e) => _audioService.ToggleMute();

    private void FlyoutVolumeSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_updatingVolumeSlider) return;
        _audioService.SetMasterVolume((float)e.NewValue);
        FlyoutVolumeText.Text = $"{Math.Round(e.NewValue)}%";
    }
}
