using IslandDesk.App.Helpers;
using IslandDesk.App.Readings;
using IslandDesk.Core.Events;
using IslandDesk.Core.Readings;
using IslandDesk.Core.Settings;
using IslandDesk.Core.Theming;
using IslandDesk.Core.Widgets;
using IslandDesk.Platform.Windows;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.Graphics;
using Windows.System;
using Windows.UI;

namespace IslandDesk.App;

public sealed partial class DesktopCanvasWindow : Window
{
    private sealed class CardEntry
    {
        public required IWidget Widget { get; init; }
        public required Border RootBorder { get; init; }
        public required Grid ContentContainer { get; init; }
        public required ContentPresenter ContentPresenter { get; init; }
        public required ScaleTransform ContentScaleTransform { get; init; }
        public required FontIcon CollapseIcon { get; init; }
        public required FontIcon PinOnTopIcon { get; init; }
        public required Button PinOnTopButton { get; init; }
        public required Button ZoomOutButton { get; init; }
        public required Button ZoomInButton { get; init; }
        public double X { get; set; }
        public double Y { get; set; }
        public double BaseWidth { get; set; }
        public double BaseHeight { get; set; }
        public double ScaleFactor { get; set; } = PinnedCardGeometry.DefaultScaleFactor;
        public double Width { get; set; }
        public double ExpandedHeight { get; set; }
        public bool IsCollapsed { get; set; }
        public bool AlwaysOnTop { get; set; }
        public bool IsTucked { get; set; }
        public int TuckSide { get; set; } // -1 = left, 1 = right, 0 = none
        public double UntuckedX { get; set; }
        public bool IsClosed { get; set; }
        public Action? CancelActiveInteraction { get; set; }
    }

    private readonly IReadingScheduler _scheduler;
    private readonly ISettingsService _settingsService;
    private readonly IThemeService _themeService;
    private readonly IEventBus _eventBus;
    private readonly WindowInteropService _windowInterop;
    private readonly MediaSessionService _mediaSessionService;
    private readonly AudioService _audioService;
    private readonly BatteryService _batteryService;
    private readonly AppShellController _shell;
    private readonly AppWindow _appWindow;
    private readonly IntPtr _hwnd;
    private readonly DispatcherTimer _eqTimer;
    private readonly DispatcherTimer _fullscreenExitTimer;
    private readonly DispatcherTimer _toastHideTimer;
    private readonly OutsideClickWatcher _outsideClickWatcher = new();
    private readonly ToastNotificationService _toastService;
    private readonly List<IDisposable> _eventSubscriptions = [];
    private readonly IDisposable _fgSubscription;
    private readonly Random _rng = new();
    private readonly Dictionary<string, CardEntry> _cards = new(StringComparer.OrdinalIgnoreCase);

    private MonitorBounds _primaryMonitor;
    private double _lastMonitorWidthDip;
    private double _lastMonitorHeightDip;
    private int _nextCardZIndex = 1;
    private bool _isClosing;
    private bool _islandManualHidden;
    private bool _isFullscreenHidden;
    private bool _isSystemPaused;
    private bool _isQuickCardOpen;
    private bool _isPlaying;
    private bool _updatingVolumeSlider;
    private string _activeQuickCardSection = "now-playing";
    private const double QuickCardWidthDip = 352;
    private int _quickCardAnimGen;
    private bool _quickCardMorphActive;
    private bool _quickCardMorphOpening;
    private double _quickCardMorphProgress;
    private long _quickCardMorphStartTick;
    private double _quickCardMorphDurationMs = 190;
    private double _quickCardTargetHeightDip = 180;
    private double _islandLeftDip;
    private double _islandTopDip;
    private double _pillWidthDip = 260;
    private double _pillHeightDip = 38;

    public DesktopCanvasWindow(
        IReadingScheduler scheduler,
        ISettingsService settingsService,
        IThemeService themeService,
        IEventBus eventBus,
        WindowInteropService windowInterop,
        MediaSessionService mediaSessionService,
        AudioService audioService,
        BatteryService batteryService,
        AppShellController shell)
    {
        _scheduler = scheduler;
        _settingsService = settingsService;
        _themeService = themeService;
        _eventBus = eventBus;
        _windowInterop = windowInterop;
        _mediaSessionService = mediaSessionService;
        _audioService = audioService;
        _batteryService = batteryService;
        _shell = shell;

        InitializeComponent();

        _hwnd = WindowHelper.GetHwnd(this);
        _appWindow = WindowHelper.GetAppWindow(this);
        WindowHelper.ConfigureBorderless(_appWindow);
        WindowHelper.StripWin32Frame(_hwnd);

        var monitors = _windowInterop.GetAllMonitors();
        _primaryMonitor = monitors.Count > 0 ? monitors[0] : new MonitorBounds("DISPLAY1", 0, 0, 1920, 1080, 96);
        var initialScale = WindowHelper.GetDpiScale(_hwnd);
        if (initialScale <= 0.1) initialScale = 1.0;
        _lastMonitorWidthDip = _primaryMonitor.Width / initialScale;
        _lastMonitorHeightDip = _primaryMonitor.Height / initialScale;

        _appWindow.MoveAndResize(new RectInt32(_primaryMonitor.Left, _primaryMonitor.Top, _primaryMonitor.Width, _primaryMonitor.Height));
        WindowHelper.StripWin32Frame(_hwnd);
        _windowInterop.AttachToProgman(_hwnd);
        _windowInterop.ConfigureOverlayWindow(
            _hwnd,
            alwaysOnTop: false,
            toolWindow: true,
            noActivate: true,
            excludeFromCapture: _settingsService.Current.General.ExcludeFromCapture);

        _toastService = new ToastNotificationService(_eventBus);
        _toastHideTimer = new DispatcherTimer();
        _toastHideTimer.Tick += (_, _) =>
        {
            _toastHideTimer.Stop();
            TaskAlertBadge.Visibility = Visibility.Collapsed;
            UpdateIslandLayout();
        };

        _eqTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
        _eqTimer.Tick += OnEqualizerTick;

        _fullscreenExitTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _fullscreenExitTimer.Tick += (_, _) =>
        {
            _fullscreenExitTimer.Stop();
            ApplyFullscreenHidden(false);
        };

        _outsideClickWatcher.OutsideClicked += OnOutsideClicked;
        RootCanvas.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnCanvasKeyDown), true);
        QuickVolumeSlider.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => _toastService.SuppressVolumeToasts = true), true);
        QuickVolumeSlider.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, _) => _toastService.SuppressVolumeToasts = false), true);
        QuickVolumeSlider.PointerCaptureLost += (_, _) => _toastService.SuppressVolumeToasts = false;

        RootCanvas.SizeChanged += (_, _) => UpdateIslandLayout();
        PillBorder.SizeChanged += (_, _) => UpdateIslandLayout();
        PillBorder.PointerEntered += (_, _) =>
        {
            if (!_isQuickCardOpen && !_isFullscreenHidden && !_islandManualHidden)
            {
                WindowHelper.AnimatePillSpringScale(PillBorder, EffectiveMotion(), 1.035f, 1.06f);
            }
        };
        PillBorder.PointerExited += (_, _) =>
        {
            if (!_isQuickCardOpen)
            {
                WindowHelper.AnimatePillSpringScale(PillBorder, EffectiveMotion(), 1f, 1f);
            }
        };
        QuickCardBorder.SizeChanged += (_, _) => UpdateHitTestRegion();

        _fgSubscription = _windowInterop.SubscribeForegroundChanged(_ => DispatcherQueue.TryEnqueue(OnForegroundChanged));

        Activated += (_, args) =>
        {
            if (args.WindowActivationState == WindowActivationState.Deactivated && _isQuickCardOpen)
            {
                SetQuickCardOpen(false);
            }
        };

        _eventSubscriptions.Add(_eventBus.Subscribe<ReadingUpdatedEvent>(_ => DispatcherQueue.TryEnqueue(RefreshReadings)));
        _eventSubscriptions.Add(_eventBus.Subscribe<MediaChangedEvent>(evt => DispatcherQueue.TryEnqueue(() => ApplyMediaState(evt))));
        _eventSubscriptions.Add(_eventBus.Subscribe<VolumeChangedEvent>(evt => DispatcherQueue.TryEnqueue(() => ApplyVolumeState(evt))));
        _eventSubscriptions.Add(_eventBus.Subscribe<ToastEvent>(evt => DispatcherQueue.TryEnqueue(() => ShowToast(evt))));
        _eventSubscriptions.Add(_eventBus.Subscribe<SettingsChangedEvent>(_ => DispatcherQueue.TryEnqueue(ApplySettings)));
        _eventSubscriptions.Add(_eventBus.Subscribe<FullscreenStateChangedEvent>(evt => DispatcherQueue.TryEnqueue(() => HandleFullscreenChanged(evt.IsFullscreen))));
        _eventSubscriptions.Add(_eventBus.Subscribe<ThemeChangedEvent>(evt => DispatcherQueue.TryEnqueue(() => ApplyElementTheme(evt.Theme.ThemeId))));

        Closed += (_, _) =>
        {
            _isClosing = true;
            StopQuickCardMorph();
            _eqTimer.Stop();
            _fullscreenExitTimer.Stop();
            _toastHideTimer.Stop();
            _outsideClickWatcher.OutsideClicked -= OnOutsideClicked;
            _outsideClickWatcher.Dispose();
            _toastService.Dispose();
            _fgSubscription.Dispose();
            foreach (var sub in _eventSubscriptions)
            {
                sub.Dispose();
            }
            _eventSubscriptions.Clear();
            foreach (var card in _cards.Values.ToList())
            {
                card.IsClosed = true;
                try { card.CancelActiveInteraction?.Invoke(); } catch { }
                try { card.Widget.OnDeactivate(); } catch (Exception ex) { LogCardError($"Close.OnDeactivate({card.Widget.Id})", ex); }
            }
            _cards.Clear();
        };

        ApplyElementTheme(_settingsService.Current.Theme.ThemeId);
        ApplySettings();
        RefreshReadings();
    }

    private void ApplyElementTheme(string? themeId)
    {
        if (Content is FrameworkElement fe)
        {
            fe.RequestedTheme = string.Equals(themeId, "light-glass", StringComparison.OrdinalIgnoreCase)
                ? ElementTheme.Light
                : ElementTheme.Dark;
        }
    }

    public void ToggleIslandVisibility()
    {
        _islandManualHidden = !_islandManualHidden;
        IslandContainer.Visibility = (_islandManualHidden || _isFullscreenHidden) ? Visibility.Collapsed : Visibility.Visible;
        if (_islandManualHidden) _isQuickCardOpen = false;
        UpdateHitTestRegion();
    }

    public void HandleDisplayChanged()
    {
        var monitors = _windowInterop.GetAllMonitors();
        _primaryMonitor = monitors.Count > 0 ? monitors[0] : new MonitorBounds("DISPLAY1", 0, 0, 1920, 1080, 96);
        _appWindow.MoveAndResize(new RectInt32(_primaryMonitor.Left, _primaryMonitor.Top, _primaryMonitor.Width, _primaryMonitor.Height));
        WindowHelper.StripWin32Frame(_hwnd);

        var (monW, monH) = GetSafeMonitorBoundsDip();

        foreach (var card in _cards.Values)
        {
            if (card.IsClosed) continue;
            var h = card.IsCollapsed ? PinnedCardGeometry.CollapsedHeightDip : card.ExpandedHeight;
            var rescaled = PinnedCardGeometry.RescaleForMonitorChange(
                new CardPlacement(card.X, card.Y, card.UntuckedX, card.IsTucked, card.TuckSide),
                card.Width,
                h,
                _lastMonitorWidthDip,
                _lastMonitorHeightDip,
                monW,
                monH);

            card.X = rescaled.X;
            card.Y = rescaled.Y;
            card.UntuckedX = rescaled.UntuckedX;
            card.IsTucked = rescaled.IsTucked;
            card.TuckSide = rescaled.TuckSide;
            Canvas.SetLeft(card.RootBorder, card.X);
            Canvas.SetTop(card.RootBorder, card.Y);
        }

        _lastMonitorWidthDip = monW;
        _lastMonitorHeightDip = monH;
        UpdateIslandLayout();
    }

    public void SetSystemPaused(bool paused)
    {
        _isSystemPaused = paused;
        if (paused)
        {
            _eqTimer.Stop();
        }
        else
        {
            var motionOff = _themeService.CurrentTokens.FastMotion == TimeSpan.Zero;
            if (_isPlaying && !motionOff && !_isFullscreenHidden && !_islandManualHidden)
            {
                if (!_eqTimer.IsEnabled) _eqTimer.Start();
            }
            RefreshReadings();
        }
    }

    private void HandleFullscreenChanged(bool isFullscreen)
    {
        if (!_settingsService.Current.Island.StepAsideOnFullscreen)
        {
            _fullscreenExitTimer.Stop();
            ApplyFullscreenHidden(false);
            return;
        }

        if (isFullscreen)
        {
            _fullscreenExitTimer.Stop();
            ApplyFullscreenHidden(true);
        }
        else if (_isFullscreenHidden)
        {
            _fullscreenExitTimer.Stop();
            _fullscreenExitTimer.Start();
        }
    }

    private void ApplyFullscreenHidden(bool hidden)
    {
        if (_isFullscreenHidden == hidden) return;
        _isFullscreenHidden = hidden;

        if (hidden)
        {
            if (_isQuickCardOpen) SetQuickCardOpen(false, instant: true);
            IslandContainer.Visibility = Visibility.Collapsed;
            WidgetsCanvas.Visibility = Visibility.Collapsed;
            _eqTimer.Stop();
        }
        else
        {
            IslandContainer.Visibility = _islandManualHidden ? Visibility.Collapsed : Visibility.Visible;
            WidgetsCanvas.Visibility = Visibility.Visible;
            var motionOff = _themeService.CurrentTokens.FastMotion == TimeSpan.Zero;
            if (_isPlaying && !motionOff && !_isSystemPaused && !_islandManualHidden)
            {
                if (!_eqTimer.IsEnabled) _eqTimer.Start();
            }
        }

        UpdateHitTestRegion();
    }

    public void AddOrFocusWidgetCard(IWidget widget, PinnedWindowState? saved)
    {
        if (_isClosing || widget is null || string.IsNullOrWhiteSpace(widget.Id))
        {
            return;
        }

        if (_cards.TryGetValue(widget.Id, out var existing))
        {
            if (existing.IsClosed)
            {
                _cards.Remove(widget.Id);
            }
            else
            {
                FocusExistingCard(existing);
                return;
            }
        }

        var (monW, monH) = GetSafeMonitorBoundsDip();
        var baseW = PinnedCardGeometry.ClampBaseWidth(saved?.Width ?? PinnedCardGeometry.DefaultWidthDip);
        var baseH = PinnedCardGeometry.ClampBaseHeight(saved?.Height ?? PinnedCardGeometry.DefaultHeightDip);
        var scaleFactor = PinnedCardGeometry.ClampScaleFactor(saved?.ScaleFactor ?? PinnedCardGeometry.DefaultScaleFactor);
        var isCollapsed = saved?.IsCollapsed ?? false;
        var alwaysOnTop = saved?.AlwaysOnTop ?? false;
        var scaled = PinnedCardGeometry.ComputeScaledSize(baseW, baseH, scaleFactor, isCollapsed);
        var expandedScaled = PinnedCardGeometry.ComputeScaledSize(baseW, baseH, scaleFactor, isCollapsed: false);

        var placement = PinnedCardGeometry.ComputeInitialPlacement(
            saved?.X,
            saved?.Y,
            scaled.Width,
            scaled.Height,
            monW,
            monH,
            saved?.IsTucked ?? false,
            saved?.TuckSide ?? 0);

        var surfaceBrush = TryGetBrush("IslandSurfaceBrush", Color.FromArgb(0xC2, 0x1F, 0x19, 0x28));
        var borderBrush = TryGetBrush("IslandSpecularBorderBrush", Color.FromArgb(0x44, 0xFF, 0xFF, 0xFF));
        var accentBrush = TryGetBrush("IslandAccentBrush", Color.FromArgb(0xFF, 0xE2, 0x8A, 0x7C));
        var textPrimaryBrush = TryGetBrush("IslandTextPrimaryBrush", Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF));
        var textSecondaryBrush = TryGetBrush("IslandTextSecondaryBrush", Color.FromArgb(0xDB, 0xEA, 0xE4, 0xF4));

        var widgetTitle = string.IsNullOrWhiteSpace(widget.Title) ? widget.Id : widget.Title;
        var widgetGlyph = string.IsNullOrWhiteSpace(widget.IconGlyph) ? "\uE8A5" : widget.IconGlyph;

        var cardBorder = new Border
        {
            Width = scaled.Width,
            Height = scaled.Height,
            CornerRadius = new CornerRadius(20),
            Background = surfaceBrush,
            BorderBrush = borderBrush,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12)
        };

        var rootGrid = new Grid { RowSpacing = 8 };
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        // Header
        var headerGrid = new Grid { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var icon = new FontIcon
        {
            Glyph = widgetGlyph,
            FontSize = 14,
            Foreground = accentBrush,
            Margin = new Thickness(2, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(icon, 0);
        headerGrid.Children.Add(icon);

        var title = new TextBlock
        {
            Text = widgetTitle,
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = textPrimaryBrush,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetColumn(title, 1);
        headerGrid.Children.Add(title);

        var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };

        var zoomOutBtn = CreateHeaderButton("\uE738", "Zoom out", compact: true);
        var zoomInBtn = CreateHeaderButton("\uE710", "Zoom in", compact: true);

        var pinOnTopIcon = new FontIcon
        {
            Glyph = alwaysOnTop ? "\uE840" : "\uE718",
            FontSize = 12,
            Foreground = alwaysOnTop ? accentBrush : textSecondaryBrush
        };
        var pinOnTopBtn = new Button
        {
            Content = pinOnTopIcon,
            Padding = new Thickness(6, 4, 6, 4),
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0)
        };
        var pinTooltip = alwaysOnTop ? "Pinned: Always on Top (canvas layer)" : "Pinned: Desktop Layer";
        ToolTipService.SetToolTip(pinOnTopBtn, pinTooltip);
        AutomationProperties.SetName(pinOnTopBtn, pinTooltip);

        var gearBtn = CreateHeaderButton("\uE713", "Settings");
        gearBtn.Click += (_, _) => _shell.ShowSettings();

        var collapseIcon = new FontIcon { Glyph = isCollapsed ? "\uE70D" : "\uE70E", FontSize = 12 };
        var collapseBtn = new Button
        {
            Content = collapseIcon,
            Padding = new Thickness(6, 4, 6, 4),
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0)
        };
        ToolTipService.SetToolTip(collapseBtn, "Collapse / Expand");
        AutomationProperties.SetName(collapseBtn, "Collapse or expand widget");

        var closeBtn = CreateHeaderButton("\uE711", "Unpin");

        btnPanel.Children.Add(zoomOutBtn);
        btnPanel.Children.Add(zoomInBtn);
        btnPanel.Children.Add(pinOnTopBtn);
        btnPanel.Children.Add(gearBtn);
        btnPanel.Children.Add(collapseBtn);
        btnPanel.Children.Add(closeBtn);
        Grid.SetColumn(btnPanel, 2);
        headerGrid.Children.Add(btnPanel);

        Grid.SetRow(headerGrid, 0);
        rootGrid.Children.Add(headerGrid);

        // Content + Resize Grip
        var contentGrid = new Grid
        {
            Visibility = isCollapsed ? Visibility.Collapsed : Visibility.Visible
        };

        var viewContent = CreateSafeWidgetView(widget, widgetTitle, textSecondaryBrush);
        var contentScaleTransform = new ScaleTransform
        {
            ScaleX = scaleFactor,
            ScaleY = scaleFactor
        };
        var presenter = new ContentPresenter
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            RenderTransform = contentScaleTransform,
            RenderTransformOrigin = new Point(0, 0)
        };
        try
        {
            presenter.Content = viewContent;
        }
        catch (Exception ex)
        {
            LogCardError($"AttachContent({widget.Id})", ex);
            presenter.Content = new TextBlock
            {
                Text = $"Could not display {widgetTitle}: {ex.Message}",
                Foreground = textSecondaryBrush,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(8)
            };
        }
        contentGrid.Children.Add(presenter);

        var resizeGrip = new Border
        {
            Width = 16,
            Height = 16,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Child = new FontIcon
            {
                Glyph = "\uE740",
                FontSize = 10,
                Opacity = 0.45,
                Foreground = textSecondaryBrush
            }
        };
        ToolTipService.SetToolTip(resizeGrip, "Drag to resize");
        AutomationProperties.SetName(resizeGrip, "Resize widget");
        contentGrid.Children.Add(resizeGrip);

        Grid.SetRow(contentGrid, 1);
        rootGrid.Children.Add(contentGrid);

        cardBorder.Child = rootGrid;
        Canvas.SetLeft(cardBorder, placement.X);
        Canvas.SetTop(cardBorder, placement.Y);
        Canvas.SetZIndex(cardBorder, ++_nextCardZIndex);

        try
        {
            WidgetsCanvas.Children.Add(cardBorder);
        }
        catch (Exception ex)
        {
            LogCardError($"AddCardToCanvas({widget.Id})", ex);
            return;
        }

        var entry = new CardEntry
        {
            Widget = widget,
            RootBorder = cardBorder,
            ContentContainer = contentGrid,
            ContentPresenter = presenter,
            ContentScaleTransform = contentScaleTransform,
            CollapseIcon = collapseIcon,
            PinOnTopIcon = pinOnTopIcon,
            PinOnTopButton = pinOnTopBtn,
            ZoomOutButton = zoomOutBtn,
            ZoomInButton = zoomInBtn,
            X = placement.X,
            Y = placement.Y,
            BaseWidth = baseW,
            BaseHeight = baseH,
            ScaleFactor = scaleFactor,
            Width = expandedScaled.Width,
            ExpandedHeight = expandedScaled.Height,
            IsCollapsed = isCollapsed,
            AlwaysOnTop = alwaysOnTop,
            IsTucked = placement.IsTucked,
            TuckSide = placement.TuckSide,
            UntuckedX = placement.UntuckedX
        };
        _cards[widget.Id] = entry;
        UpdateZoomControlsUi(entry);

        try
        {
            widget.OnActivate();
        }
        catch (Exception ex)
        {
            LogCardError($"OnActivate({widget.Id})", ex);
        }

        WireCardInteractions(entry, headerGrid, resizeGrip, zoomOutBtn, zoomInBtn, pinOnTopBtn, collapseBtn, closeBtn);
        var (swooshDx, swooshDy) = ComputeIslandCenterDelta(placement.X, placement.Y, scaled.Width, scaled.Height);
        WindowHelper.AnimateMagicSwooshIn(cardBorder, swooshDx, swooshDy, EffectiveMotion());
        UpdateHitTestRegion();
        _ = PersistCardStateAsync(entry);
    }

    private (double DeltaX, double DeltaY) ComputeIslandCenterDelta(double cardX, double cardY, double cardWidth, double cardHeight)
    {
        var containerW = (_isQuickCardOpen || _quickCardMorphActive) ? Math.Max(_pillWidthDip, QuickCardWidthDip) : _pillWidthDip;
        var pillCenterX = _islandLeftDip + containerW / 2.0;
        var pillCenterY = _islandTopDip + _pillHeightDip / 2.0;
        var cardCenterX = cardX + cardWidth / 2.0;
        var cardCenterY = cardY + cardHeight / 2.0;
        return (
            PinnedCardGeometry.SanitizeFinite(pillCenterX - cardCenterX, 0.0),
            PinnedCardGeometry.SanitizeFinite(pillCenterY - cardCenterY, 0.0));
    }

    private async Task PersistUnpinAsync(string widgetId)
    {
        try
        {
            await _settingsService.UpdateAsync(s =>
            {
                s.PinnedWindows.RemoveAll(p => string.Equals(p.WidgetId, widgetId, StringComparison.OrdinalIgnoreCase));
            });
        }
        catch (Exception ex)
        {
            LogCardError($"Unpin.Persist({widgetId})", ex);
        }
    }

    private void FocusExistingCard(CardEntry existing)
    {
        var (monW, monH) = GetSafeMonitorBoundsDip();
        var h = existing.IsCollapsed ? PinnedCardGeometry.CollapsedHeightDip : existing.ExpandedHeight;
        if (existing.IsTucked)
        {
            existing.IsTucked = false;
            existing.TuckSide = 0;
            existing.X = existing.UntuckedX;
        }

        var (clampedX, clampedY) = PinnedCardGeometry.ClampPosition(existing.X, existing.Y, existing.Width, h, monW, monH, 0.0);
        existing.X = clampedX;
        existing.Y = clampedY;
        existing.UntuckedX = clampedX;
        Canvas.SetLeft(existing.RootBorder, existing.X);
        Canvas.SetTop(existing.RootBorder, existing.Y);
        BringCardToFront(existing);
        WindowHelper.AnimatePillSpringPulse(existing.RootBorder, EffectiveMotion(), 1.02f, 1.02f);

        try
        {
            existing.Widget.OnActivate();
        }
        catch (Exception ex)
        {
            LogCardError($"FocusOnActivate({existing.Widget.Id})", ex);
        }

        UpdateHitTestRegion();
        _ = PersistCardStateAsync(existing);
    }

    private object CreateSafeWidgetView(IWidget widget, string widgetTitle, Brush textSecondaryBrush)
    {
        object? viewContent;
        try
        {
            viewContent = widget.CreateView();
        }
        catch (Exception ex)
        {
            LogCardError($"CreateView({widget.Id})", ex);
            return new TextBlock
            {
                Text = $"Could not load {widgetTitle}: {ex.Message}",
                Foreground = textSecondaryBrush,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(8)
            };
        }

        if (viewContent is null)
        {
            return new TextBlock
            {
                Text = $"{widgetTitle} returned no view.",
                Foreground = textSecondaryBrush,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(8)
            };
        }

        if (viewContent is FrameworkElement fe)
        {
            var parent = VisualTreeHelper.GetParent(fe) ?? fe.Parent;
            if (parent is not null)
            {
                // Some widgets cache a single UserControl instance shared with HubWindow.
                // Prefer creating an independent copy via a public parameterless constructor so both stay live.
                var parameterlessCtor = fe.GetType().GetConstructor(Type.EmptyTypes);
                if (parameterlessCtor is not null)
                {
                    try
                    {
                        var clone = parameterlessCtor.Invoke(null);
                        if (clone is not null)
                        {
                            return clone;
                        }
                    }
                    catch (Exception ex)
                    {
                        LogCardError($"CloneView({widget.Id})", ex);
                    }
                }

                // Fallback: cleanly detach from a ContentPresenter so WinUI does not crash with "already a child".
                if (parent is ContentPresenter cp && ReferenceEquals(cp.Content, fe))
                {
                    try
                    {
                        cp.Content = null;
                        return fe;
                    }
                    catch (Exception ex)
                    {
                        LogCardError($"DetachView({widget.Id})", ex);
                    }
                }

                return new TextBlock
                {
                    Text = $"{widgetTitle} is currently open in Hub. Switch widgets in Hub and pin again.",
                    Foreground = textSecondaryBrush,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(8)
                };
            }
        }

        return viewContent;
    }

    private void WireCardInteractions(
        CardEntry entry,
        Grid headerGrid,
        Border resizeGrip,
        Button zoomOutBtn,
        Button zoomInBtn,
        Button pinOnTopBtn,
        Button collapseBtn,
        Button closeBtn)
    {
        var dragging = false;
        var resizing = false;
        Pointer? activeDragPointer = null;
        Pointer? activeResizePointer = null;
        WindowHelper.PointInt32Native startCursor = default;
        double startX = 0, startY = 0, startBaseW = 0, startBaseH = 0;

        void EndDrag(Pointer? pointer, bool commitSnapOrTuck)
        {
            if (!dragging) return;
            dragging = false;
            var toRelease = pointer ?? activeDragPointer;
            activeDragPointer = null;
            if (toRelease is not null)
            {
                TryReleasePointerCapture(headerGrid, toRelease);
            }

            if (entry.IsClosed || _isClosing) return;

            if (commitSnapOrTuck)
            {
                var (monW, monH) = GetSafeMonitorBoundsDip();
                var h = entry.IsCollapsed ? PinnedCardGeometry.CollapsedHeightDip : entry.ExpandedHeight;
                var snapped = PinnedCardGeometry.ApplySnapOrTuck(
                    entry.X,
                    entry.Y,
                    entry.Width,
                    h,
                    monW,
                    monH);

                entry.X = snapped.X;
                entry.Y = snapped.Y;
                entry.UntuckedX = snapped.UntuckedX;
                entry.IsTucked = snapped.IsTucked;
                entry.TuckSide = snapped.TuckSide;

                Canvas.SetLeft(entry.RootBorder, entry.X);
                Canvas.SetTop(entry.RootBorder, entry.Y);
                UpdateHitTestRegion();
                _ = PersistCardStateAsync(entry);
            }
        }

        void EndResize(Pointer? pointer, bool persist)
        {
            if (!resizing) return;
            resizing = false;
            var toRelease = pointer ?? activeResizePointer;
            activeResizePointer = null;
            if (toRelease is not null)
            {
                TryReleasePointerCapture(resizeGrip, toRelease);
            }

            if (entry.IsClosed || _isClosing) return;

            if (persist)
            {
                UpdateHitTestRegion();
                _ = PersistCardStateAsync(entry);
            }
        }

        entry.CancelActiveInteraction = () =>
        {
            var canCommit = !entry.IsClosed && !_isClosing;
            EndDrag(activeDragPointer, commitSnapOrTuck: canCommit);
            EndResize(activeResizePointer, persist: canCommit);
        };

        void ToggleCardCollapse()
        {
            if (entry.IsClosed || _isClosing) return;
            entry.IsCollapsed = !entry.IsCollapsed;
            entry.ContentContainer.Visibility = entry.IsCollapsed ? Visibility.Collapsed : Visibility.Visible;
            ApplyCardGeometry(entry, clampToMonitor: true);
            entry.CollapseIcon.Glyph = entry.IsCollapsed ? "\uE70D" : "\uE70E";
            UpdateHitTestRegion();
            _ = PersistCardStateAsync(entry);
        }

        void ApplyZoomDelta(double delta)
        {
            if (entry.IsClosed || _isClosing) return;
            var nextScale = PinnedCardGeometry.StepScaleFactor(entry.ScaleFactor, delta);
            if (Math.Abs(nextScale - entry.ScaleFactor) < 0.001) return;
            entry.ScaleFactor = nextScale;
            ApplyCardGeometry(entry, clampToMonitor: true);
            UpdateZoomControlsUi(entry);
            UpdateHitTestRegion();
            _ = PersistCardStateAsync(entry);
        }

        entry.ContentContainer.SizeChanged += (_, _) =>
        {
            if (entry.IsClosed || _isClosing) return;
            UpdateCardContentScale(entry);
        };

        headerGrid.DoubleTapped += (_, e) =>
        {
            if (entry.IsClosed || _isClosing) return;
            if (IsWithinButton(e.OriginalSource as DependencyObject, headerGrid)) return;
            e.Handled = true;
            ToggleCardCollapse();
        };

        headerGrid.PointerWheelChanged += (_, e) =>
        {
            if (entry.IsClosed || _isClosing) return;
            if (!e.KeyModifiers.HasFlag(VirtualKeyModifiers.Control)) return;
            var delta = e.GetCurrentPoint(headerGrid).Properties.MouseWheelDelta;
            if (delta == 0) return;
            e.Handled = true;
            ApplyZoomDelta(delta > 0 ? PinnedCardGeometry.ScaleStep : -PinnedCardGeometry.ScaleStep);
        };

        headerGrid.PointerPressed += (_, e) =>
        {
            if (entry.IsClosed || _isClosing) return;
            if (IsWithinButton(e.OriginalSource as DependencyObject, headerGrid)) return;
            if (!e.GetCurrentPoint(headerGrid).Properties.IsLeftButtonPressed) return;
            if (!WindowHelper.GetCursorPos(out var pt)) return;
            BringCardToFront(entry);
            dragging = true;
            activeDragPointer = e.Pointer;
            startCursor = pt;
            startX = entry.X;
            startY = entry.Y;
            TryCapturePointer(headerGrid, e.Pointer);
        };

        headerGrid.PointerMoved += (_, _) =>
        {
            if (!dragging || entry.IsClosed || _isClosing || !WindowHelper.GetCursorPos(out var pt)) return;
            var scale = SafeGetDpiScale();
            var (monW, monH) = GetSafeMonitorBoundsDip();
            var h = entry.IsCollapsed ? PinnedCardGeometry.CollapsedHeightDip : entry.ExpandedHeight;

            var rawX = startX + (pt.X - startCursor.X) / scale;
            var rawY = startY + (pt.Y - startCursor.Y) / scale;
            (entry.X, entry.Y) = PinnedCardGeometry.ClampDuringDrag(rawX, rawY, entry.Width, h, monW, monH);
            Canvas.SetLeft(entry.RootBorder, entry.X);
            Canvas.SetTop(entry.RootBorder, entry.Y);
            UpdateHitTestRegion();
        };

        headerGrid.PointerReleased += (_, e) => EndDrag(e.Pointer, commitSnapOrTuck: true);
        headerGrid.PointerCaptureLost += (_, e) => EndDrag(e.Pointer, commitSnapOrTuck: true);
        headerGrid.PointerCanceled += (_, e) => EndDrag(e.Pointer, commitSnapOrTuck: true);

        entry.RootBorder.PointerEntered += (_, _) =>
        {
            if (!entry.IsTucked || dragging || resizing || entry.IsClosed || _isClosing) return;
            entry.X = entry.UntuckedX;
            Canvas.SetLeft(entry.RootBorder, entry.X);
            UpdateHitTestRegion();
        };

        entry.RootBorder.PointerExited += (_, _) =>
        {
            if (!entry.IsTucked || dragging || resizing || entry.IsClosed || _isClosing) return;
            var (monW, _) = GetSafeMonitorBoundsDip();
            entry.X = PinnedCardGeometry.ComputeTuckedX(entry.TuckSide, entry.Width, monW);
            Canvas.SetLeft(entry.RootBorder, entry.X);
            UpdateHitTestRegion();
        };

        resizeGrip.PointerPressed += (_, e) =>
        {
            if (entry.IsClosed || _isClosing || entry.IsCollapsed) return;
            if (!e.GetCurrentPoint(resizeGrip).Properties.IsLeftButtonPressed) return;
            if (!WindowHelper.GetCursorPos(out var pt)) return;
            BringCardToFront(entry);
            resizing = true;
            activeResizePointer = e.Pointer;
            startCursor = pt;
            startBaseW = entry.BaseWidth;
            startBaseH = entry.BaseHeight;
            TryCapturePointer(resizeGrip, e.Pointer);
        };

        resizeGrip.PointerMoved += (_, _) =>
        {
            if (!resizing || entry.IsClosed || _isClosing || !WindowHelper.GetCursorPos(out var pt)) return;
            var dpiScale = SafeGetDpiScale();
            var totalScale = dpiScale * PinnedCardGeometry.ClampScaleFactor(entry.ScaleFactor);
            entry.BaseWidth = PinnedCardGeometry.ClampBaseWidth(startBaseW + (pt.X - startCursor.X) / totalScale);
            entry.BaseHeight = PinnedCardGeometry.ClampBaseHeight(startBaseH + (pt.Y - startCursor.Y) / totalScale);
            ApplyCardGeometry(entry, clampToMonitor: false);
            UpdateHitTestRegion();
        };

        resizeGrip.PointerReleased += (_, e) => EndResize(e.Pointer, persist: true);
        resizeGrip.PointerCaptureLost += (_, e) => EndResize(e.Pointer, persist: true);
        resizeGrip.PointerCanceled += (_, e) => EndResize(e.Pointer, persist: true);

        zoomOutBtn.Click += (_, _) => ApplyZoomDelta(-PinnedCardGeometry.ScaleStep);
        zoomInBtn.Click += (_, _) => ApplyZoomDelta(PinnedCardGeometry.ScaleStep);

        pinOnTopBtn.Click += (_, _) =>
        {
            if (entry.IsClosed || _isClosing) return;
            entry.AlwaysOnTop = !entry.AlwaysOnTop;
            var accentBrush = TryGetBrush("IslandAccentBrush", Color.FromArgb(0xFF, 0xE2, 0x8A, 0x7C));
            var textSecondaryBrush = TryGetBrush("IslandTextSecondaryBrush", Color.FromArgb(0xDB, 0xEA, 0xE4, 0xF4));
            entry.PinOnTopIcon.Glyph = entry.AlwaysOnTop ? "\uE840" : "\uE718";
            entry.PinOnTopIcon.Foreground = entry.AlwaysOnTop ? accentBrush : textSecondaryBrush;
            var tooltip = entry.AlwaysOnTop ? "Pinned: Always on Top (canvas layer)" : "Pinned: Desktop Layer";
            ToolTipService.SetToolTip(pinOnTopBtn, tooltip);
            AutomationProperties.SetName(pinOnTopBtn, tooltip);
            _ = PersistCardStateAsync(entry);
        };

        collapseBtn.Click += (_, _) => ToggleCardCollapse();

        closeBtn.Click += (_, _) =>
        {
            if (entry.IsClosed) return;
            entry.IsClosed = true;
            try { entry.CancelActiveInteraction?.Invoke(); } catch { }

            var cardHeight = entry.IsCollapsed ? PinnedCardGeometry.CollapsedHeightDip : entry.ExpandedHeight;
            var (swooshDx, swooshDy) = ComputeIslandCenterDelta(entry.X, entry.Y, entry.Width, cardHeight);
            var completed = false;

            void CompleteClose()
            {
                if (completed || _isClosing) return;
                completed = true;

                var hasCurrent = _cards.TryGetValue(entry.Widget.Id, out var current);
                var isStillUnpinned = !hasCurrent || ReferenceEquals(current, entry);

                if (isStillUnpinned)
                {
                    try { entry.Widget.OnDeactivate(); } catch (Exception ex) { LogCardError($"Unpin.OnDeactivate({entry.Widget.Id})", ex); }
                }

                try { WidgetsCanvas.Children.Remove(entry.RootBorder); } catch { }
                try { entry.ContentPresenter.Content = null; } catch { }

                if (hasCurrent && ReferenceEquals(current, entry))
                {
                    _cards.Remove(entry.Widget.Id);
                }

                UpdateHitTestRegion();

                if (isStillUnpinned)
                {
                    _ = PersistUnpinAsync(entry.Widget.Id);
                    ProcessOptimizer.TrimWorkingSet();
                }
            }

            WindowHelper.AnimateMagicSwooshOut(entry.RootBorder, swooshDx, swooshDy, EffectiveMotion(), CompleteClose);
        };
    }

    private void ApplyCardGeometry(CardEntry entry, bool clampToMonitor)
    {
        var expanded = PinnedCardGeometry.ComputeScaledSize(entry.BaseWidth, entry.BaseHeight, entry.ScaleFactor, isCollapsed: false);
        var currentH = entry.IsCollapsed ? PinnedCardGeometry.CollapsedHeightDip : expanded.Height;
        entry.Width = expanded.Width;
        entry.ExpandedHeight = expanded.Height;
        entry.RootBorder.Width = entry.Width;
        entry.RootBorder.Height = currentH;

        if (clampToMonitor)
        {
            var (monW, monH) = GetSafeMonitorBoundsDip();
            if (entry.IsTucked && entry.Width < monW)
            {
                entry.UntuckedX = PinnedCardGeometry.ComputeUntuckedX(entry.TuckSide, entry.Width, monW);
                entry.X = PinnedCardGeometry.ComputeTuckedX(entry.TuckSide, entry.Width, monW);
                var (_, clampedY) = PinnedCardGeometry.ClampPosition(0.0, entry.Y, entry.Width, currentH, monW, monH, 0.0);
                entry.Y = clampedY;
            }
            else
            {
                entry.IsTucked = false;
                entry.TuckSide = 0;
                (entry.X, entry.Y) = PinnedCardGeometry.ClampPosition(entry.X, entry.Y, entry.Width, currentH, monW, monH, 0.0);
                entry.UntuckedX = entry.X;
            }
            Canvas.SetLeft(entry.RootBorder, entry.X);
            Canvas.SetTop(entry.RootBorder, entry.Y);
        }

        UpdateCardContentScale(entry);
    }

    private static void UpdateCardContentScale(CardEntry entry)
    {
        if (entry.IsCollapsed) return;
        var scale = PinnedCardGeometry.ClampScaleFactor(entry.ScaleFactor);
        entry.ContentScaleTransform.ScaleX = scale;
        entry.ContentScaleTransform.ScaleY = scale;
        var w = entry.ContentContainer.ActualWidth;
        var h = entry.ContentContainer.ActualHeight;
        if (double.IsFinite(w) && w > 0.0 && double.IsFinite(h) && h > 0.0)
        {
            entry.ContentPresenter.Width = w / scale;
            entry.ContentPresenter.Height = h / scale;
        }
    }

    private static void UpdateZoomControlsUi(CardEntry entry)
    {
        var pct = (int)Math.Round(PinnedCardGeometry.ClampScaleFactor(entry.ScaleFactor) * 100.0);
        entry.ZoomOutButton.IsEnabled = entry.ScaleFactor > PinnedCardGeometry.MinScaleFactor + 0.001;
        entry.ZoomInButton.IsEnabled = entry.ScaleFactor < PinnedCardGeometry.MaxScaleFactor - 0.001;
        ToolTipService.SetToolTip(entry.ZoomOutButton, $"Zoom out ({pct}%) · Ctrl+Wheel");
        ToolTipService.SetToolTip(entry.ZoomInButton, $"Zoom in ({pct}%) · Ctrl+Wheel");
    }

    private void BringCardToFront(CardEntry entry)
    {
        Canvas.SetZIndex(entry.RootBorder, ++_nextCardZIndex);
    }

    private double SafeGetDpiScale() =>
        PinnedCardGeometry.SanitizeDpiScale(WindowHelper.GetDpiScale(_hwnd));

    private int SafeScaleDip(double dip)
    {
        var value = PinnedCardGeometry.SanitizeFinite(dip, 0.0) * SafeGetDpiScale();
        if (!double.IsFinite(value)) return 0;
        return (int)Math.Ceiling(Math.Clamp(value, -32768.0, 32768.0));
    }

    private (double WidthDip, double HeightDip) GetSafeMonitorBoundsDip()
    {
        var scale = SafeGetDpiScale();
        var monW = PinnedCardGeometry.SanitizeFinite(_primaryMonitor.Width / scale, 0.0);
        var monH = PinnedCardGeometry.SanitizeFinite(_primaryMonitor.Height / scale, 0.0);
        return (Math.Max(0.0, monW), Math.Max(0.0, monH));
    }

    private static Brush TryGetBrush(string key, Color fallback)
    {
        try
        {
            if (Application.Current?.Resources is { } resources &&
                resources.TryGetValue(key, out var value) &&
                value is Brush brush)
            {
                return brush;
            }
        }
        catch
        {
        }

        return new SolidColorBrush(fallback);
    }

    private static bool TryCapturePointer(UIElement element, Pointer pointer)
    {
        try
        {
            return element.CapturePointer(pointer);
        }
        catch
        {
            return false;
        }
    }

    private static void TryReleasePointerCapture(UIElement element, Pointer pointer)
    {
        try
        {
            element.ReleasePointerCapture(pointer);
        }
        catch
        {
        }
    }

    private static bool IsWithinButton(DependencyObject? source, DependencyObject stopAt)
    {
        var current = source;
        while (current is not null && !ReferenceEquals(current, stopAt))
        {
            if (current is ButtonBase)
            {
                return true;
            }
            current = VisualTreeHelper.GetParent(current);
        }
        return false;
    }

    private static void LogCardError(string context, Exception ex)
    {
        try
        {
            var logDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "IslandDesk");
            Directory.CreateDirectory(logDir);
            File.AppendAllText(
                Path.Combine(logDir, "crash.log"),
                $"[{DateTimeOffset.Now:O}] DesktopCanvas.{context}: {ex}\r\n");
        }
        catch
        {
        }
    }

    private static Button CreateHeaderButton(string glyph, string tooltip, bool compact = false)
    {
        var btn = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = compact ? 11 : 12 },
            Padding = compact ? new Thickness(4, 4, 4, 4) : new Thickness(6, 4, 6, 4),
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0)
        };
        ToolTipService.SetToolTip(btn, tooltip);
        AutomationProperties.SetName(btn, tooltip);
        return btn;
    }

    private async Task PersistCardStateAsync(CardEntry entry)
    {
        if (entry.IsClosed || _isClosing) return;
        try
        {
            var x = PinnedCardGeometry.SanitizeFinite(entry.IsTucked ? entry.UntuckedX : entry.X, 0.0);
            var y = PinnedCardGeometry.SanitizeFinite(entry.Y, 0.0);
            var width = PinnedCardGeometry.ClampBaseWidth(entry.BaseWidth);
            var height = PinnedCardGeometry.ClampBaseHeight(entry.BaseHeight);
            var scaleFactor = PinnedCardGeometry.ClampScaleFactor(entry.ScaleFactor);
            var alwaysOnTop = entry.AlwaysOnTop;
            var isCollapsed = entry.IsCollapsed;
            var isTucked = entry.IsTucked;
            var tuckSide = isTucked ? entry.TuckSide : 0;
            var monitorId = _primaryMonitor.DeviceName;
            var widgetId = entry.Widget.Id;

            await _settingsService.UpdateAsync(s =>
            {
                var existing = s.PinnedWindows.FirstOrDefault(p =>
                    string.Equals(p.WidgetId, widgetId, StringComparison.OrdinalIgnoreCase));
                if (existing is null)
                {
                    existing = new PinnedWindowState { WidgetId = widgetId };
                    s.PinnedWindows.Add(existing);
                }

                existing.MonitorId = monitorId;
                existing.X = x;
                existing.Y = y;
                existing.Width = width;
                existing.Height = height;
                existing.AlwaysOnTop = alwaysOnTop;
                existing.IsCollapsed = isCollapsed;
                existing.ScaleFactor = scaleFactor;
                existing.IsTucked = isTucked;
                existing.TuckSide = tuckSide;
            });
        }
        catch (Exception ex)
        {
            LogCardError($"PersistCardState({entry.Widget.Id})", ex);
        }
    }

    private void ApplySettings()
    {
        var settings = _settingsService.Current;
        _pillHeightDip = settings.Island.Size switch
        {
            IslandSize.Compact => 34,
            IslandSize.Large => 44,
            _ => 38
        };

        PillBorder.Height = _pillHeightDip;
        PillBorder.CornerRadius = new CornerRadius(_pillHeightDip / 2.0);

        _windowInterop.ConfigureOverlayWindow(
            _hwnd,
            alwaysOnTop: false,
            toolWindow: true,
            noActivate: true,
            excludeFromCapture: settings.General.ExcludeFromCapture);

        if (!settings.Island.StepAsideOnFullscreen && _isFullscreenHidden)
        {
            _fullscreenExitTimer.Stop();
            ApplyFullscreenHidden(false);
        }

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
        foreach (var reading in ordered)
        {
            var itemPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 5,
                VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                Padding = new Thickness(4, 4, 4, 4)
            };
            var providerId = reading.ProviderId;
            itemPanel.PointerPressed += (_, e) =>
            {
                e.Handled = true;
                OpenQuickCardSection(providerId);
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

            itemPanel.Children.Add(new TextBlock
            {
                Text = reading.DisplayText,
                FontSize = 12,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = (Brush)Application.Current.Resources["IslandTextPrimaryBrush"],
                VerticalAlignment = VerticalAlignment.Center
            });

            ReadingsPanel.Children.Add(itemPanel);
        }

        UpdateIslandLayout();
    }

    private void UpdateIslandLayout()
    {
        PillBorder.Measure(new Size(1200, 100));
        var measuredW = PillBorder.ActualWidth > 10 ? PillBorder.ActualWidth : PillBorder.DesiredSize.Width;
        _pillWidthDip = Math.Clamp(Math.Ceiling(measuredW) + (PillBorder.ActualWidth > 10 ? 0 : 12), 180, 960);

        var scale = WindowHelper.GetDpiScale(_hwnd);
        if (scale <= 0.1) scale = 1.0;
        // Single exact center axis shared with HubWindow (derived from monitor bounds + DPI).
        var monW = _primaryMonitor.Width / scale;
        var monH = _primaryMonitor.Height / scale;
        var containerW = (_isQuickCardOpen || _quickCardMorphActive) ? Math.Max(_pillWidthDip, QuickCardWidthDip) : _pillWidthDip;

        (_islandLeftDip, _islandTopDip) = _settingsService.Current.Island.Position switch
        {
            IslandPosition.TopLeft => (16, 10),
            IslandPosition.TopRight => (monW - containerW - 16, 10),
            IslandPosition.BottomCenter => ((monW - containerW) / 2.0, monH - _pillHeightDip - 14),
            IslandPosition.LeftSide => (16, (monH - _pillHeightDip) / 2.0),
            IslandPosition.RightSide => (monW - containerW - 16, (monH - _pillHeightDip) / 2.0),
            _ => (Math.Round((monW - containerW) / 2.0), 10)
        };

        Canvas.SetLeft(IslandContainer, _islandLeftDip);
        Canvas.SetTop(IslandContainer, _islandTopDip);
        UpdateHitTestRegion();
    }

    private void UpdateHitTestRegion()
    {
        var rects = new List<(int X, int Y, int Width, int Height, int Radius)>();

        if (!_islandManualHidden && IslandContainer.Visibility == Visibility.Visible)
        {
            var containerW = (_isQuickCardOpen || _quickCardMorphActive) ? Math.Max(_pillWidthDip, QuickCardWidthDip) : _pillWidthDip;
            var pillX = _islandLeftDip + (containerW - _pillWidthDip) / 2.0;
            rects.Add((
                WindowHelper.ScaleDip(_hwnd, pillX),
                WindowHelper.ScaleDip(_hwnd, _islandTopDip),
                WindowHelper.ScaleDip(_hwnd, _pillWidthDip),
                WindowHelper.ScaleDip(_hwnd, _pillHeightDip),
                WindowHelper.ScaleDip(_hwnd, _pillHeightDip / 2.0)));

            if (_isQuickCardOpen || _quickCardMorphActive)
            {
                var p = _quickCardMorphActive ? Math.Clamp(_quickCardMorphProgress, 0.0, 1.0) : 1.0;
                if (p > 0.02)
                {
                    var cardW = Math.Max(140, QuickCardWidthDip * (0.48 + 0.52 * p));
                    var cardH = Math.Max(28, _quickCardTargetHeightDip * p);
                    var cardX = _islandLeftDip + (containerW - cardW) / 2.0;
                    var cardY = _islandTopDip + _pillHeightDip + 8 * p;
                    rects.Add((
                        WindowHelper.ScaleDip(_hwnd, cardX),
                        WindowHelper.ScaleDip(_hwnd, cardY),
                        WindowHelper.ScaleDip(_hwnd, cardW),
                        WindowHelper.ScaleDip(_hwnd, cardH),
                        WindowHelper.ScaleDip(_hwnd, Math.Min(20, cardH / 2.0))));
                }
            }
        }

        if (!_isFullscreenHidden)
        {
            foreach (var card in _cards.Values)
            {
                if (card.IsClosed) continue;
                var h = card.IsCollapsed ? PinnedCardGeometry.CollapsedHeightDip : card.ExpandedHeight;
                if (!double.IsFinite(card.X) || !double.IsFinite(card.Y) || !double.IsFinite(card.Width) || !double.IsFinite(h) || card.Width <= 0 || h <= 0)
                {
                    continue;
                }
                rects.Add((
                    SafeScaleDip(card.X),
                    SafeScaleDip(card.Y),
                    SafeScaleDip(card.Width),
                    SafeScaleDip(h),
                    SafeScaleDip(20)));
            }
        }

        WindowHelper.ApplyCombinedRgn(_hwnd, rects);
    }

    private MotionLevel EffectiveMotion() =>
        _themeService.CurrentTokens.FastMotion == TimeSpan.Zero
            ? MotionLevel.Off
            : _settingsService.Current.Theme.Motion;

    private void SetQuickCardOpen(bool open, bool instant = false)
    {
        ++_quickCardAnimGen;
        _isQuickCardOpen = open;
        var motion = instant ? MotionLevel.Off : EffectiveMotion();

        if (open)
        {
            var (vol, muted) = _audioService.GetMasterVolume();
            ApplyVolumeState(new VolumeChangedEvent(vol, muted));
            QuickCardBorder.Visibility = Visibility.Visible;
            QuickCardBorder.InvalidateMeasure();
            QuickCardBorder.Measure(new Size(QuickCardWidthDip, 600));
            _quickCardTargetHeightDip = Math.Max(120, Math.Ceiling(QuickCardBorder.DesiredSize.Height));
            QuickCardBorder.UpdateLayout();
            _outsideClickWatcher.Start(IsPointInsideQuickCardOrPill);
            WindowHelper.AnimatePillSpringPulse(PillBorder, motion, 1.035f, 1.055f);

            if (motion == MotionLevel.Off)
            {
                StopQuickCardMorph();
                _quickCardMorphProgress = 1.0;
                QuickCardBorder.Opacity = 1.0;
                UpdateIslandLayout();
                return;
            }

            StartQuickCardMorph(opening: true, motion);
            return;
        }

        _outsideClickWatcher.Stop();
        WindowHelper.AnimatePillSpringScale(PillBorder, motion, 1f, 1f);

        if (motion == MotionLevel.Off || QuickCardBorder.Visibility != Visibility.Visible)
        {
            StopQuickCardMorph();
            _quickCardMorphProgress = 0.0;
            QuickCardBorder.Visibility = Visibility.Collapsed;
            QuickCardBorder.Opacity = 0.0;
            UpdateIslandLayout();
            return;
        }

        StartQuickCardMorph(opening: false, motion);
    }

    private void StartQuickCardMorph(bool opening, MotionLevel motion)
    {
        _quickCardMorphOpening = opening;
        _quickCardMorphDurationMs = motion switch
        {
            MotionLevel.Calm => opening ? 260 : 190,
            MotionLevel.Lively => opening ? 145 : 120,
            _ => opening ? 195 : 145
        };
        _quickCardMorphStartTick = System.Diagnostics.Stopwatch.GetTimestamp();
        if (!_quickCardMorphActive)
        {
            _quickCardMorphActive = true;
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += OnQuickCardMorphFrame;
        }
        UpdateIslandLayout();
    }

    private void StopQuickCardMorph()
    {
        if (_quickCardMorphActive)
        {
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= OnQuickCardMorphFrame;
            _quickCardMorphActive = false;
        }
    }

    private void OnQuickCardMorphFrame(object? sender, object e)
    {
        var elapsedMs = System.Diagnostics.Stopwatch.GetElapsedTime(_quickCardMorphStartTick).TotalMilliseconds;
        var rawT = Math.Clamp(elapsedMs / _quickCardMorphDurationMs, 0.0, 1.0);
        var p = _quickCardMorphOpening
            ? WindowHelper.SpringEaseOut(rawT)
            : (1.0 - WindowHelper.EaseInCubic(rawT));

        _quickCardMorphProgress = p;
        QuickCardBorder.Opacity = Math.Clamp(p * 1.15, 0.0, 1.0);
        // Sync Win32 rounded HRGN on EVERY frame — zero black box can ever leak outside the card!
        UpdateHitTestRegion();

        if (rawT >= 1.0)
        {
            StopQuickCardMorph();
            if (!_quickCardMorphOpening)
            {
                QuickCardBorder.Visibility = Visibility.Collapsed;
                QuickCardBorder.Opacity = 0.0;
            }
            else
            {
                QuickCardBorder.Opacity = 1.0;
            }
            UpdateIslandLayout();
        }
    }

    private bool IsPointInsideQuickCardOrPill(int screenX, int screenY)
    {
        if (_islandManualHidden || IslandContainer.Visibility != Visibility.Visible)
        {
            return false;
        }

        var containerW = _isQuickCardOpen ? Math.Max(_pillWidthDip, QuickCardWidthDip) : _pillWidthDip;
        var pillLeft = _primaryMonitor.Left + WindowHelper.ScaleDip(_hwnd, _islandLeftDip + (containerW - _pillWidthDip) / 2.0);
        var pillTop = _primaryMonitor.Top + WindowHelper.ScaleDip(_hwnd, _islandTopDip);
        var pillRight = pillLeft + WindowHelper.ScaleDip(_hwnd, _pillWidthDip);
        var pillBottom = pillTop + WindowHelper.ScaleDip(_hwnd, _pillHeightDip);
        if (screenX >= pillLeft && screenX < pillRight && screenY >= pillTop && screenY < pillBottom)
        {
            return true;
        }

        if (_isQuickCardOpen)
        {
            var cardH = Math.Max(120, Math.Ceiling(QuickCardBorder.ActualHeight > 10 ? QuickCardBorder.ActualHeight : QuickCardBorder.DesiredSize.Height));
            var cardLeft = _primaryMonitor.Left + WindowHelper.ScaleDip(_hwnd, _islandLeftDip + (containerW - QuickCardWidthDip) / 2.0);
            var cardTop = _primaryMonitor.Top + WindowHelper.ScaleDip(_hwnd, _islandTopDip + _pillHeightDip + 8);
            var cardRight = cardLeft + WindowHelper.ScaleDip(_hwnd, QuickCardWidthDip);
            var cardBottom = cardTop + WindowHelper.ScaleDip(_hwnd, cardH);
            if (screenX >= cardLeft && screenX < cardRight && screenY >= cardTop && screenY < cardBottom)
            {
                return true;
            }
        }

        return false;
    }

    private void OnOutsideClicked()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isQuickCardOpen)
            {
                SetQuickCardOpen(false);
            }
        });
    }

    private void OnCanvasKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape && _isQuickCardOpen)
        {
            e.Handled = true;
            SetQuickCardOpen(false);
        }
    }

    private void OpenQuickCardSection(string providerId)
    {
        if (_isQuickCardOpen && string.Equals(_activeQuickCardSection, providerId, StringComparison.OrdinalIgnoreCase))
        {
            SetQuickCardOpen(false);
            return;
        }

        _activeQuickCardSection = providerId;
        QuickMediaCard.Visibility = string.Equals(providerId, "now-playing", StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible : Visibility.Collapsed;
        QuickVolumeCard.Visibility = string.Equals(providerId, "volume", StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible : Visibility.Collapsed;
        QuickBatteryCard.Visibility = string.Equals(providerId, "battery", StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible : Visibility.Collapsed;
        QuickClockCard.Visibility = string.Equals(providerId, "clock", StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible : Visibility.Collapsed;

        // If unknown provider, fall back to media + volume.
        if (QuickMediaCard.Visibility == Visibility.Collapsed &&
            QuickVolumeCard.Visibility == Visibility.Collapsed &&
            QuickBatteryCard.Visibility == Visibility.Collapsed &&
            QuickClockCard.Visibility == Visibility.Collapsed)
        {
            QuickMediaCard.Visibility = Visibility.Visible;
            QuickVolumeCard.Visibility = Visibility.Visible;
        }

        if (QuickBatteryCard.Visibility == Visibility.Visible)
        {
            var (pct, charging, saver, remaining, _) = _batteryService.GetStatus();
            QuickBatteryPercentText.Text = $"{pct}%";
            QuickBatteryBar.Value = pct;
            var status = charging ? "Charging / Plugged in" : (saver ? "On battery (Saver on)" : "On battery");
            if (!charging && remaining is { TotalMinutes: > 0 } rem)
            {
                status += $" · {(int)rem.TotalHours}h {rem.Minutes}m left";
            }
            QuickBatteryDetailText.Text = status;
        }

        if (QuickClockCard.Visibility == Visibility.Visible)
        {
            var now = DateTime.Now;
            QuickClockTimeText.Text = now.ToString("h:mm tt");
            QuickClockDateText.Text = now.ToString("dddd, MMMM d");
        }

        SetQuickCardOpen(true);
    }

    private void OnForegroundChanged()
    {
        if (_isClosing) return;
        try
        {
            var isFullscreen = _windowInterop.IsFullscreenAppActive(_shell.OwnWindowHandles);
            _eventBus.Publish(new FullscreenStateChangedEvent(isFullscreen));

            var isDesktop = _windowInterop.IsDesktopOrOwnWindowForeground(_shell.OwnWindowHandles);
            if (isDesktop)
            {
                _windowInterop.BringAboveDesktop(_hwnd);
                UpdateHitTestRegion();
            }
            else
            {
                foreach (var card in _cards.Values)
                {
                    try { card.CancelActiveInteraction?.Invoke(); } catch { }
                }
                _windowInterop.SendToDesktopBottom(_hwnd);
            }

            _shell.SyncWallpaperZOrder(_hwnd, isDesktop);
        }
        catch (Exception ex)
        {
            LogCardError("OnForegroundChanged", ex);
        }
    }

    private void ApplyMediaState(MediaChangedEvent evt)
    {
        _isPlaying = evt.IsPlaying && !string.IsNullOrWhiteSpace(evt.Title);
        QuickMediaTitle.Text = string.IsNullOrWhiteSpace(evt.Title) ? "Nothing playing" : evt.Title;
        QuickMediaArtist.Text = string.IsNullOrWhiteSpace(evt.Artist) ? "Open media player to start" : evt.Artist;
        QuickPlayPauseIcon.Glyph = evt.IsPlaying ? "\uE769" : "\uE768";

        var motionOff = _themeService.CurrentTokens.FastMotion == TimeSpan.Zero;
        EqualizerPanel.Visibility = _isPlaying ? Visibility.Visible : Visibility.Collapsed;

        if (_isPlaying && !motionOff && !_isFullscreenHidden && !_isSystemPaused && !_islandManualHidden)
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
        QuickVolumeSlider.Value = evt.VolumePercent;
        _updatingVolumeSlider = false;
        QuickVolumeText.Text = evt.IsMuted ? "Mute" : $"{Math.Round(evt.VolumePercent)}%";
        QuickVolumeIcon.Glyph = evt.IsMuted ? "\uE74F" : "\uE767";
    }

    private void ShowToast(ToastEvent evt)
    {
        var label = string.IsNullOrWhiteSpace(evt.Subtitle)
            ? evt.Title
            : $"{evt.Title} · {evt.Subtitle}";
        TaskAlertText.Text = label;
        TaskAlertBadge.Visibility = Visibility.Visible;
        UpdateIslandLayout();

        var motion = EffectiveMotion();
        WindowHelper.AnimatePillSpringPulse(PillBorder, motion, 1.045f, 1.07f);
        WindowHelper.AnimateContentCrossFade(TaskAlertBadge, motion);

        _toastHideTimer.Stop();
        _toastHideTimer.Interval = evt.Duration > TimeSpan.Zero ? evt.Duration : TimeSpan.FromMilliseconds(2500);
        _toastHideTimer.Start();
    }

    private void OnEqualizerTick(object? sender, object e)
    {
        EqBar1.Height = _rng.Next(4, 15);
        EqBar2.Height = _rng.Next(6, 17);
        EqBar3.Height = _rng.Next(4, 15);
        EqBar4.Height = _rng.Next(6, 17);
    }

    private void PillBorder_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_isQuickCardOpen)
        {
            SetQuickCardOpen(false);
        }
        else
        {
            OpenQuickCardSection("now-playing");
        }
    }

    private void OpenTimerFromQuickCard_Click(object sender, RoutedEventArgs e)
    {
        SetQuickCardOpen(false);
        _shell.ShowHub("timer");
    }

    private void OpenCalendarFromQuickCard_Click(object sender, RoutedEventArgs e)
    {
        SetQuickCardOpen(false);
        _shell.ShowHub("calendar");
    }

    private void HubButton_Click(object sender, RoutedEventArgs e) => _shell.ToggleHub();

    private void OpenHubFromQuickCard_Click(object sender, RoutedEventArgs e)
    {
        SetQuickCardOpen(false);
        _shell.ShowHub();
    }

    private void OpenSettingsFromQuickCard_Click(object sender, RoutedEventArgs e)
    {
        SetQuickCardOpen(false);
        _shell.ShowSettings();
    }

    private void PrevMedia_Click(object sender, RoutedEventArgs e) => _ = _mediaSessionService.PreviousAsync();
    private void PlayPauseMedia_Click(object sender, RoutedEventArgs e) => _ = _mediaSessionService.TogglePlayPauseAsync();
    private void NextMedia_Click(object sender, RoutedEventArgs e) => _ = _mediaSessionService.NextAsync();
    private void MuteToggle_Click(object sender, RoutedEventArgs e) => _audioService.ToggleMute();

    private void QuickVolumeSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_updatingVolumeSlider) return;
        _audioService.SetMasterVolume((float)e.NewValue);
        QuickVolumeText.Text = $"{Math.Round(e.NewValue)}%";
    }
}
