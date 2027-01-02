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
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.Graphics;
using Windows.System;

namespace IslandDesk.App;

public sealed partial class DesktopCanvasWindow : Window
{
    private const double EdgeSnapThresholdDip = 20.0;
    private const double EdgeSnapMarginDip = 16.0;
    private const double EdgeTuckTriggerDip = 8.0;
    private const double EdgeTuckPeekDip = 6.0;

    private sealed class CardEntry
    {
        public required IWidget Widget { get; init; }
        public required Border RootBorder { get; init; }
        public required Grid ContentContainer { get; init; }
        public required FontIcon CollapseIcon { get; init; }
        public required FontIcon PinOnTopIcon { get; init; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Width { get; set; }
        public double ExpandedHeight { get; set; }
        public bool IsCollapsed { get; set; }
        public bool AlwaysOnTop { get; set; }
        public bool IsTucked { get; set; }
        public int TuckSide { get; set; } // -1 = left, 1 = right, 0 = none
        public double UntuckedX { get; set; }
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
            foreach (var card in _cards.Values)
            {
                card.Widget.OnDeactivate();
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

        var scale = WindowHelper.GetDpiScale(_hwnd);
        if (scale <= 0.1) scale = 1.0;
        var monW = _primaryMonitor.Width / scale;
        var monH = _primaryMonitor.Height / scale;
        var ratioX = _lastMonitorWidthDip > 100 ? monW / _lastMonitorWidthDip : 1.0;
        var ratioY = _lastMonitorHeightDip > 100 ? monH / _lastMonitorHeightDip : 1.0;

        foreach (var card in _cards.Values)
        {
            var h = card.IsCollapsed ? 48 : card.ExpandedHeight;
            if (card.IsTucked)
            {
                card.UntuckedX = card.TuckSide < 0 ? EdgeSnapMarginDip : Math.Max(EdgeSnapMarginDip, monW - card.Width - EdgeSnapMarginDip);
                card.X = card.TuckSide < 0 ? -card.Width + EdgeTuckPeekDip : monW - EdgeTuckPeekDip;
            }
            else
            {
                card.X = Math.Clamp(card.X * ratioX, 0, Math.Max(0, monW - card.Width));
            }
            card.Y = Math.Clamp(card.Y * ratioY, 0, Math.Max(0, monH - h));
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
        if (_cards.ContainsKey(widget.Id))
        {
            return;
        }

        var scale = WindowHelper.GetDpiScale(_hwnd);
        var monW = _primaryMonitor.Width / scale;
        var monH = _primaryMonitor.Height / scale;

        var w = saved is { Width: >= 240 } ? saved.Width : 360;
        var h = saved is { Height: >= 200 } ? saved.Height : 420;
        var x = saved is not null && saved.X > 0 ? Math.Clamp(saved.X, 8, Math.Max(8, monW - w - 8)) : Math.Max(16, monW - w - 24);
        var y = saved is not null && saved.Y > 0 ? Math.Clamp(saved.Y, 8, Math.Max(8, monH - h - 8)) : 68;
        var isCollapsed = saved?.IsCollapsed ?? false;
        var alwaysOnTop = saved?.AlwaysOnTop ?? false;

        var cardBorder = new Border
        {
            Width = w,
            Height = isCollapsed ? 48 : h,
            CornerRadius = new CornerRadius(20),
            Background = (Brush)Application.Current.Resources["IslandSurfaceBrush"],
            BorderBrush = (Brush)Application.Current.Resources["IslandSpecularBorderBrush"],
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
            Glyph = widget.IconGlyph,
            FontSize = 14,
            Foreground = (Brush)Application.Current.Resources["IslandAccentBrush"],
            Margin = new Thickness(2, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(icon, 0);
        headerGrid.Children.Add(icon);

        var title = new TextBlock
        {
            Text = widget.Title,
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = (Brush)Application.Current.Resources["IslandTextPrimaryBrush"],
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetColumn(title, 1);
        headerGrid.Children.Add(title);

        var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };

        var pinOnTopIcon = new FontIcon
        {
            Glyph = alwaysOnTop ? "\uE840" : "\uE718",
            FontSize = 12,
            Foreground = alwaysOnTop
                ? (Brush)Application.Current.Resources["IslandAccentBrush"]
                : (Brush)Application.Current.Resources["IslandTextSecondaryBrush"]
        };
        var pinOnTopBtn = new Button
        {
            Content = pinOnTopIcon,
            Padding = new Thickness(6, 4, 6, 4),
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0)
        };
        ToolTipService.SetToolTip(pinOnTopBtn, alwaysOnTop ? "Pinned: Always on Top" : "Pinned: Desktop Layer");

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

        var closeBtn = CreateHeaderButton("\uE711", "Unpin");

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
        object viewContent;
        try
        {
            viewContent = widget.CreateView();
        }
        catch (Exception ex)
        {
            viewContent = new TextBlock
            {
                Text = $"Could not load {widget.Title}: {ex.Message}",
                Foreground = (Brush)Application.Current.Resources["IslandTextSecondaryBrush"],
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(8)
            };
        }
        var presenter = new ContentPresenter { Content = viewContent };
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
                Foreground = (Brush)Application.Current.Resources["IslandTextSecondaryBrush"]
            }
        };
        ToolTipService.SetToolTip(resizeGrip, "Drag to resize");
        contentGrid.Children.Add(resizeGrip);

        Grid.SetRow(contentGrid, 1);
        rootGrid.Children.Add(contentGrid);

        cardBorder.Child = rootGrid;
        Canvas.SetLeft(cardBorder, x);
        Canvas.SetTop(cardBorder, y);
        WidgetsCanvas.Children.Add(cardBorder);

        var entry = new CardEntry
        {
            Widget = widget,
            RootBorder = cardBorder,
            ContentContainer = contentGrid,
            CollapseIcon = collapseIcon,
            PinOnTopIcon = pinOnTopIcon,
            X = x,
            Y = y,
            Width = w,
            ExpandedHeight = h,
            IsCollapsed = isCollapsed,
            AlwaysOnTop = alwaysOnTop,
            UntuckedX = x
        };
        _cards[widget.Id] = entry;
        widget.OnActivate();

        WireCardInteractions(entry, headerGrid, resizeGrip, pinOnTopBtn, collapseBtn, closeBtn);
        WindowHelper.AnimateEntrance(cardBorder, _settingsService.Current.Theme.Motion, fromScale: 0.94f, fromOffsetY: 8f);
        UpdateHitTestRegion();
        _ = PersistCardStateAsync(entry);
    }

    private void WireCardInteractions(CardEntry entry, Grid headerGrid, Border resizeGrip, Button pinOnTopBtn, Button collapseBtn, Button closeBtn)
    {
        var dragging = false;
        var resizing = false;
        WindowHelper.PointInt32Native startCursor = default;
        double startX = 0, startY = 0, startW = 0, startH = 0;

        void ToggleCardCollapse()
        {
            entry.IsCollapsed = !entry.IsCollapsed;
            entry.ContentContainer.Visibility = entry.IsCollapsed ? Visibility.Collapsed : Visibility.Visible;
            entry.RootBorder.Height = entry.IsCollapsed ? 48 : entry.ExpandedHeight;
            entry.CollapseIcon.Glyph = entry.IsCollapsed ? "\uE70D" : "\uE70E";
            UpdateHitTestRegion();
            _ = PersistCardStateAsync(entry);
        }

        headerGrid.DoubleTapped += (_, e) =>
        {
            e.Handled = true;
            ToggleCardCollapse();
        };

        headerGrid.PointerPressed += (_, e) =>
        {
            if (!WindowHelper.GetCursorPos(out var pt)) return;
            dragging = true;
            startCursor = pt;
            startX = entry.X;
            startY = entry.Y;
            headerGrid.CapturePointer(e.Pointer);
        };

        headerGrid.PointerMoved += (_, _) =>
        {
            if (!dragging || !WindowHelper.GetCursorPos(out var pt)) return;
            var scale = WindowHelper.GetDpiScale(_hwnd);
            if (scale <= 0.1) scale = 1.0;
            var monW = _primaryMonitor.Width / scale;
            var monH = _primaryMonitor.Height / scale;
            var h = entry.IsCollapsed ? 48 : entry.ExpandedHeight;

            // Allow dragging slightly past left/right edges so edge-tuck can engage cleanly.
            entry.X = Math.Clamp(startX + (pt.X - startCursor.X) / scale, -entry.Width + EdgeTuckPeekDip, monW - EdgeTuckPeekDip);
            entry.Y = Math.Clamp(startY + (pt.Y - startCursor.Y) / scale, 0, Math.Max(0, monH - h));
            Canvas.SetLeft(entry.RootBorder, entry.X);
            Canvas.SetTop(entry.RootBorder, entry.Y);
            UpdateHitTestRegion();
        };

        headerGrid.PointerReleased += (_, e) =>
        {
            if (!dragging) return;
            dragging = false;
            headerGrid.ReleasePointerCapture(e.Pointer);

            var scale = WindowHelper.GetDpiScale(_hwnd);
            if (scale <= 0.1) scale = 1.0;
            var monW = _primaryMonitor.Width / scale;
            var monH = _primaryMonitor.Height / scale;
            var h = entry.IsCollapsed ? 48 : entry.ExpandedHeight;

            if (entry.X <= -EdgeTuckTriggerDip)
            {
                entry.IsTucked = true;
                entry.TuckSide = -1;
                entry.UntuckedX = EdgeSnapMarginDip;
                entry.X = -entry.Width + EdgeTuckPeekDip;
            }
            else if (entry.X + entry.Width >= monW + EdgeTuckTriggerDip)
            {
                entry.IsTucked = true;
                entry.TuckSide = 1;
                entry.UntuckedX = Math.Max(EdgeSnapMarginDip, monW - entry.Width - EdgeSnapMarginDip);
                entry.X = monW - EdgeTuckPeekDip;
            }
            else
            {
                entry.IsTucked = false;
                entry.TuckSide = 0;

                // Edge snap within 20 DIP with 16 DIP screen margin.
                if (entry.X <= EdgeSnapThresholdDip)
                    entry.X = EdgeSnapMarginDip;
                else if (Math.Abs((entry.X + entry.Width) - monW) <= EdgeSnapThresholdDip)
                    entry.X = Math.Max(EdgeSnapMarginDip, monW - entry.Width - EdgeSnapMarginDip);
                else
                    entry.X = Math.Clamp(entry.X, 0, Math.Max(0, monW - entry.Width));

                if (entry.Y <= EdgeSnapThresholdDip)
                    entry.Y = EdgeSnapMarginDip;
                else if (Math.Abs((entry.Y + h) - monH) <= EdgeSnapThresholdDip)
                    entry.Y = Math.Max(EdgeSnapMarginDip, monH - h - EdgeSnapMarginDip);
                else
                    entry.Y = Math.Clamp(entry.Y, 0, Math.Max(0, monH - h));

                entry.UntuckedX = entry.X;
            }

            Canvas.SetLeft(entry.RootBorder, entry.X);
            Canvas.SetTop(entry.RootBorder, entry.Y);
            UpdateHitTestRegion();
            _ = PersistCardStateAsync(entry);
        };

        entry.RootBorder.PointerEntered += (_, _) =>
        {
            if (!entry.IsTucked || dragging) return;
            entry.X = entry.UntuckedX;
            Canvas.SetLeft(entry.RootBorder, entry.X);
            UpdateHitTestRegion();
        };

        entry.RootBorder.PointerExited += (_, _) =>
        {
            if (!entry.IsTucked || dragging) return;
            var scale = WindowHelper.GetDpiScale(_hwnd);
            if (scale <= 0.1) scale = 1.0;
            var monW = _primaryMonitor.Width / scale;
            entry.X = entry.TuckSide < 0 ? -entry.Width + EdgeTuckPeekDip : monW - EdgeTuckPeekDip;
            Canvas.SetLeft(entry.RootBorder, entry.X);
            UpdateHitTestRegion();
        };

        resizeGrip.PointerPressed += (_, e) =>
        {
            if (entry.IsCollapsed || !WindowHelper.GetCursorPos(out var pt)) return;
            resizing = true;
            startCursor = pt;
            startW = entry.Width;
            startH = entry.ExpandedHeight;
            resizeGrip.CapturePointer(e.Pointer);
        };

        resizeGrip.PointerMoved += (_, _) =>
        {
            if (!resizing || !WindowHelper.GetCursorPos(out var pt)) return;
            var scale = WindowHelper.GetDpiScale(_hwnd);
            if (scale <= 0.1) scale = 1.0;
            entry.Width = Math.Clamp(startW + (pt.X - startCursor.X) / scale, 260, 760);
            entry.ExpandedHeight = Math.Clamp(startH + (pt.Y - startCursor.Y) / scale, 220, 820);
            entry.RootBorder.Width = entry.Width;
            entry.RootBorder.Height = entry.ExpandedHeight;
            UpdateHitTestRegion();
        };

        resizeGrip.PointerReleased += (_, e) =>
        {
            if (!resizing) return;
            resizing = false;
            resizeGrip.ReleasePointerCapture(e.Pointer);
            UpdateHitTestRegion();
            _ = PersistCardStateAsync(entry);
        };

        pinOnTopBtn.Click += (_, _) =>
        {
            entry.AlwaysOnTop = !entry.AlwaysOnTop;
            entry.PinOnTopIcon.Glyph = entry.AlwaysOnTop ? "\uE840" : "\uE718";
            entry.PinOnTopIcon.Foreground = entry.AlwaysOnTop
                ? (Brush)Application.Current.Resources["IslandAccentBrush"]
                : (Brush)Application.Current.Resources["IslandTextSecondaryBrush"];
            ToolTipService.SetToolTip(pinOnTopBtn, entry.AlwaysOnTop ? "Pinned: Always on Top" : "Pinned: Desktop Layer");
            _ = PersistCardStateAsync(entry);
        };

        collapseBtn.Click += (_, _) => ToggleCardCollapse();

        closeBtn.Click += async (_, _) =>
        {
            entry.Widget.OnDeactivate();
            WidgetsCanvas.Children.Remove(entry.RootBorder);
            _cards.Remove(entry.Widget.Id);
            UpdateHitTestRegion();
            await _settingsService.UpdateAsync(s =>
            {
                s.PinnedWindows.RemoveAll(p => string.Equals(p.WidgetId, entry.Widget.Id, StringComparison.OrdinalIgnoreCase));
            });
        };
    }

    private static Button CreateHeaderButton(string glyph, string tooltip)
    {
        var btn = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 12 },
            Padding = new Thickness(6, 4, 6, 4),
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0)
        };
        ToolTipService.SetToolTip(btn, tooltip);
        return btn;
    }

    private Task PersistCardStateAsync(CardEntry entry)
    {
        return _settingsService.UpdateAsync(s =>
        {
            var existing = s.PinnedWindows.FirstOrDefault(p =>
                string.Equals(p.WidgetId, entry.Widget.Id, StringComparison.OrdinalIgnoreCase));
            if (existing is null)
            {
                existing = new PinnedWindowState { WidgetId = entry.Widget.Id };
                s.PinnedWindows.Add(existing);
            }

            existing.MonitorId = _primaryMonitor.DeviceName;
            existing.X = entry.IsTucked ? entry.UntuckedX : entry.X;
            existing.Y = entry.Y;
            existing.Width = entry.Width;
            existing.Height = entry.ExpandedHeight;
            existing.AlwaysOnTop = entry.AlwaysOnTop;
            existing.IsCollapsed = entry.IsCollapsed;
        });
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
                var h = card.IsCollapsed ? 48 : card.ExpandedHeight;
                rects.Add((
                    WindowHelper.ScaleDip(_hwnd, card.X),
                    WindowHelper.ScaleDip(_hwnd, card.Y),
                    WindowHelper.ScaleDip(_hwnd, card.Width),
                    WindowHelper.ScaleDip(_hwnd, h),
                    WindowHelper.ScaleDip(_hwnd, 20)));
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
        var isFullscreen = _windowInterop.IsFullscreenAppActive(_shell.OwnWindowHandles);
        _eventBus.Publish(new FullscreenStateChangedEvent(isFullscreen));

        var isDesktop = _windowInterop.IsDesktopOrOwnWindowForeground(_shell.OwnWindowHandles);
        if (isDesktop)
        {
            _windowInterop.BringAboveDesktop(_hwnd);
        }
        else
        {
            _windowInterop.SendToDesktopBottom(_hwnd);
        }

        _shell.SyncWallpaperZOrder(_hwnd, isDesktop);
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
