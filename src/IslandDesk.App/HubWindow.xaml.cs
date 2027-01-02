using IslandDesk.App.Helpers;
using IslandDesk.Core.Events;
using IslandDesk.Core.Readings;
using IslandDesk.Core.Settings;
using IslandDesk.Core.Widgets;
using IslandDesk.Platform.Windows;
using IslandDesk.Theming;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.System;

namespace IslandDesk.App;

public sealed partial class HubWindow : Window
{
    private readonly IWidgetRegistry _registry;
    private readonly IReadingScheduler _scheduler;
    private readonly ISettingsService _settingsService;
    private readonly IEventBus _eventBus;
    private readonly WindowInteropService _windowInterop;
    private readonly AppShellController _shell;
    private readonly GlassBackdropHelper _backdrop = new();
    private readonly OutsideClickWatcher _outsideClickWatcher = new();
    private readonly AppWindow _appWindow;
    private readonly IntPtr _hwnd;

    private const byte RestingHubAlpha = 238; // Subtle glass translucency so AuroraSilk shows through

    private IWidget? _activeWidget;
    private bool _hubMorphActive;
    private bool _hubMorphOpening;
    private long _hubMorphStartTick;
    private double _hubMorphDurationMs = 200;
    private int _hubFullWidthPx = 975;
    private int _hubFullHeightPx = 700;
    private bool _isDragging;
    private WindowHelper.PointInt32Native _dragStartCursor;
    private PointInt32 _dragStartWindowPos;

    public HubWindow(
        IWidgetRegistry registry,
        IReadingScheduler scheduler,
        ISettingsService settingsService,
        IEventBus eventBus,
        WindowInteropService windowInterop,
        AppShellController shell)
    {
        _registry = registry;
        _scheduler = scheduler;
        _settingsService = settingsService;
        _eventBus = eventBus;
        _windowInterop = windowInterop;
        _shell = shell;

        InitializeComponent();

        _hwnd = WindowHelper.GetHwnd(this);
        _appWindow = WindowHelper.GetAppWindow(this);
        WindowHelper.ConfigureBorderless(_appWindow);
        WindowHelper.StripWin32Frame(_hwnd);
        WindowHelper.SetWindowAlpha(_hwnd, RestingHubAlpha);

        var settings = _settingsService.Current;
        // Rely on semantic IslandSurfaceBrush (updated live on theme switch) to avoid
        // hard-coded colors and DesktopAcrylicController crash on Win11 24H2 secondary HWNDs.

        _windowInterop.ConfigureOverlayWindow(
            _hwnd,
            alwaysOnTop: false,
            toolWindow: true,
            noActivate: false,
            excludeFromCapture: settings.General.ExcludeFromCapture);

        CenterOnPrimaryMonitor(800, 600);

        _eventBus.Subscribe<ReadingUpdatedEvent>(_ => DispatcherQueue.TryEnqueue(RefreshTopReadings));
        _eventBus.Subscribe<SettingsChangedEvent>(_ => DispatcherQueue.TryEnqueue(UpdateTaskbarButtonState));
        _eventBus.Subscribe<ThemeChangedEvent>(evt => DispatcherQueue.TryEnqueue(() =>
        {
            var t = string.Equals(evt.Theme.ThemeId, "oled-black", StringComparison.OrdinalIgnoreCase)
                ? "#05040A"
                : (string.Equals(evt.Theme.ThemeId, "light-glass", StringComparison.OrdinalIgnoreCase) ? "#F6F5FA" : "#1F1A2E");
            _backdrop.UpdateTint(t);
            ApplyElementTheme(evt.Theme.ThemeId);
        }));

        _outsideClickWatcher.OutsideClicked += OnOutsideClicked;
        HubRootBorder.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnHubKeyDown), true);
        Activated += (_, args) =>
        {
            if (args.WindowActivationState != WindowActivationState.Deactivated && Visible)
            {
                WindowHelper.StripWin32Frame(_hwnd);
                WindowHelper.ApplyPillRegionFromWindowRect(_hwnd, 20);
                AttachOutsideClickWatcher();
            }
        };

        Closed += (_, _) =>
        {
            StopHubMorph();
            _outsideClickWatcher.OutsideClicked -= OnOutsideClicked;
            _outsideClickWatcher.Dispose();
            _activeWidget?.OnDeactivate();
            _backdrop.Dispose();
        };

        UpdateTaskbarButtonState();
        RefreshTopReadings();
        RebuildWidgetRail(null);

        var first = _registry.GetAll().FirstOrDefault();
        if (first is not null)
        {
            SelectWidget(first.Id);
        }
        ApplyElementTheme(settings.Theme.ThemeId);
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

    public void ShowHub()
    {
        _appWindow.Show(true);
        WindowHelper.StripWin32Frame(_hwnd);
        _activeWidget?.OnActivate();
        RefreshTopReadings();
        AttachOutsideClickWatcher();

        var motion = _settingsService.Current.Theme.Motion;
        if (motion == MotionLevel.Off)
        {
            StopHubMorph();
            WindowHelper.SetWindowAlpha(_hwnd, RestingHubAlpha);
            WindowHelper.ApplyPillRegionFromWindowRect(_hwnd, 20);
            return;
        }

        StartHubMorph(opening: true, motion);
    }

    public void HideHub()
    {
        _outsideClickWatcher.Stop();
        var motion = _settingsService.Current.Theme.Motion;
        if (motion == MotionLevel.Off)
        {
            StopHubMorph();
            WindowHelper.SetWindowAlpha(_hwnd, 0);
            _activeWidget?.OnDeactivate();
            _appWindow.Hide();
            ProcessOptimizer.TrimWorkingSet();
            return;
        }

        StartHubMorph(opening: false, motion);
    }

    private void StartHubMorph(bool opening, MotionLevel motion)
    {
        _hubFullWidthPx = Math.Max(320, _appWindow.Size.Width);
        _hubFullHeightPx = Math.Max(280, _appWindow.Size.Height);
        _hubMorphOpening = opening;
        _hubMorphDurationMs = motion switch
        {
            MotionLevel.Calm => opening ? 260 : 190,
            MotionLevel.Lively => opening ? 145 : 115,
            _ => opening ? 200 : 145
        };
        _hubMorphStartTick = System.Diagnostics.Stopwatch.GetTimestamp();
        if (!_hubMorphActive)
        {
            _hubMorphActive = true;
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += OnHubMorphFrame;
        }
    }

    private void StopHubMorph()
    {
        if (_hubMorphActive)
        {
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= OnHubMorphFrame;
            _hubMorphActive = false;
        }
    }

    private void OnHubMorphFrame(object? sender, object e)
    {
        var elapsedMs = System.Diagnostics.Stopwatch.GetElapsedTime(_hubMorphStartTick).TotalMilliseconds;
        var rawT = Math.Clamp(elapsedMs / _hubMorphDurationMs, 0.0, 1.0);
        var p = _hubMorphOpening
            ? WindowHelper.SpringEaseOut(rawT)
            : (1.0 - WindowHelper.EaseInCubic(rawT));

        var r = (int)Math.Round(20 * WindowHelper.GetDpiScale(_hwnd));
        WindowHelper.ApplyClippedRoundRectFromTopCenter(_hwnd, _hubFullWidthPx, _hubFullHeightPx, p, r);
        WindowHelper.SetWindowAlpha(_hwnd, (byte)Math.Clamp((int)Math.Round(RestingHubAlpha * p), 0, RestingHubAlpha));

        if (rawT >= 1.0)
        {
            StopHubMorph();
            if (_hubMorphOpening)
            {
                WindowHelper.SetWindowAlpha(_hwnd, RestingHubAlpha);
                WindowHelper.ApplyPillRegionFromWindowRect(_hwnd, 20);
            }
            else
            {
                WindowHelper.SetWindowAlpha(_hwnd, 0);
                _activeWidget?.OnDeactivate();
                _appWindow.Hide();
                ProcessOptimizer.TrimWorkingSet();
            }
        }
    }

    private void AttachOutsideClickWatcher()
    {
        _outsideClickWatcher.Start(() =>
        {
            var pos = _appWindow.Position;
            var size = _appWindow.Size;
            return new OutsideClickWatcher.ScreenRect(pos.X, pos.Y, pos.X + size.Width, pos.Y + size.Height);
        });
    }

    private void OnOutsideClicked()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (Visible)
            {
                HideHub();
            }
        });
    }

    private void OnHubKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape && Visible)
        {
            e.Handled = true;
            HideHub();
        }
    }

    public void SelectWidget(string widgetId)
    {
        var next = _registry.GetById(widgetId);
        if (next is null) return;

        if (!ReferenceEquals(_activeWidget, next))
        {
            _activeWidget?.OnDeactivate();
            _activeWidget = next;
            try
            {
                WidgetHostPresenter.Content = next.CreateView();
            }
            catch (Exception ex)
            {
                var logDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "IslandDesk");
                Directory.CreateDirectory(logDir);
                File.AppendAllText(Path.Combine(logDir, "crash.log"),
                    $"[{DateTimeOffset.Now:O}] HubWidgetCreate({next.Id}): {ex}\r\n");
                WidgetHostPresenter.Content = new TextBlock
                {
                    Text = $"Could not load {next.Title}: {ex.Message}",
                    Foreground = (Brush)Application.Current.Resources["IslandTextSecondaryBrush"],
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(12)
                };
            }
        }

        ActiveWidgetTitleText.Text = next.Title;
        ActiveWidgetContextText.Text = next.SearchKeywords.Length > 0
            ? string.Join(" · ", next.SearchKeywords.Take(3))
            : next.Id;
        _activeWidget.OnActivate();
        RebuildWidgetRail(SearchBox.Text);
        WindowHelper.AnimateContentCrossFade(WidgetHostPresenter, _settingsService.Current.Theme.Motion);
    }

    private void CenterOnPrimaryMonitor(int widthDip, int heightDip)
    {
        var width = WindowHelper.ScaleDip(_hwnd, widthDip);
        var height = WindowHelper.ScaleDip(_hwnd, heightDip);
        var topOffset = WindowHelper.ScaleDip(_hwnd, 62);
        var monitors = _windowInterop.GetAllMonitors();
        var mon = monitors.Count > 0 ? monitors[0] : new MonitorBounds("DISPLAY1", 0, 0, 1920, 1080, 96);
        width = Math.Min(width, Math.Max(320, mon.Width - 32));
        height = Math.Min(height, Math.Max(280, mon.Height - 48));
        var x = mon.Left + (mon.Width - width) / 2;
        var y = mon.Top + topOffset;
        _appWindow.MoveAndResize(new RectInt32(x, y, width, height));
        WindowHelper.ApplyPillRegionFromWindowRect(_hwnd, 20);
    }

    private void RefreshTopReadings()
    {
        var readings = _scheduler.GetOrderedReadings()
            .Where(r => r.IsActive && !string.IsNullOrWhiteSpace(r.DisplayText))
            .ToList();

        TopReadingsStrip.Children.Clear();
        foreach (var r in readings)
        {
            var sp = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (!string.IsNullOrWhiteSpace(r.IconGlyph))
            {
                sp.Children.Add(new FontIcon
                {
                    Glyph = r.IconGlyph,
                    FontSize = 11,
                    Foreground = (Brush)Application.Current.Resources["IslandTextTertiaryBrush"],
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            var tb = new TextBlock
            {
                Text = r.DisplayText,
                FontSize = 11,
                FontWeight = Microsoft.UI.Text.FontWeights.Normal,
                Foreground = (Brush)Application.Current.Resources["IslandTextSecondaryBrush"],
                VerticalAlignment = VerticalAlignment.Center,
                MaxLines = 1,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(tb, FontNumeralAlignment.Tabular);
            sp.Children.Add(tb);
            TopReadingsStrip.Children.Add(sp);
        }
    }

    private void RebuildWidgetRail(string? query)
    {
        var widgets = _registry.Search(query);
        WidgetRailGrid.Children.Clear();
        WidgetRailGrid.ColumnDefinitions.Clear();

        var columns = Math.Max(1, (int)Math.Ceiling(widgets.Count / 2.0));
        for (var c = 0; c < columns; c++)
        {
            WidgetRailGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        }

        var activeRailBrush = Application.Current.Resources.TryGetValue("IslandActiveRailBrush", out var arb) && arb is Brush b
            ? b
            : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var borderBrush = (Brush)Application.Current.Resources["IslandBorderBrush"];
        var primaryBrush = (Brush)Application.Current.Resources["IslandTextPrimaryBrush"];
        var secondaryBrush = (Brush)Application.Current.Resources["IslandTextSecondaryBrush"];
        var transparentBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent);

        for (var i = 0; i < widgets.Count; i++)
        {
            var w = widgets[i];
            var isSelected = _activeWidget is not null && string.Equals(_activeWidget.Id, w.Id, StringComparison.OrdinalIgnoreCase);
            var safeGlyph = string.IsNullOrWhiteSpace(w.IconGlyph) ? "\uE71D" : w.IconGlyph;

            var btn = new Button
            {
                Tag = w.Id,
                Width = 36,
                Height = 36,
                Padding = new Thickness(0),
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(isSelected ? 1 : 0),
                BorderBrush = isSelected ? borderBrush : transparentBrush,
                Background = isSelected ? activeRailBrush : transparentBrush,
                Foreground = isSelected ? primaryBrush : secondaryBrush,
                Content = new FontIcon { Glyph = safeGlyph, FontSize = 15 }
            };

            ToolTipService.SetToolTip(btn, w.Title);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(btn, w.Title);
            btn.Click += (_, _) => SelectWidget(w.Id);

            Grid.SetRow(btn, i / columns);
            Grid.SetColumn(btn, i % columns);
            WidgetRailGrid.Children.Add(btn);
        }
    }

    private void UpdateTaskbarButtonState()
    {
        var hidden = _settingsService.Current.Island.HideTaskbar;
        TaskbarToggleIcon.Glyph = hidden ? "\uE8A7" : "\uE75B";
        ToolTipService.SetToolTip(TaskbarToggleButton, hidden ? "Show Windows Taskbar" : "Hide Windows Taskbar");
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        RebuildWidgetRail(SearchBox.Text);
    }

    private void PinWidget_Click(object sender, RoutedEventArgs e)
    {
        if (_activeWidget is not null)
        {
            _shell.PinWidget(_activeWidget);
        }
    }

    private async void TaskbarToggle_Click(object sender, RoutedEventArgs e)
    {
        await _shell.ToggleTaskbarAsync();
    }

    private void Settings_Click(object sender, RoutedEventArgs e) => _shell.ShowSettings();
    private void Close_Click(object sender, RoutedEventArgs e) => HideHub();

    private void Header_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (sender is UIElement el && WindowHelper.GetCursorPos(out var pt))
        {
            _isDragging = true;
            _dragStartCursor = pt;
            _dragStartWindowPos = _appWindow.Position;
            el.CapturePointer(e.Pointer);
        }
    }

    private void Header_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDragging || !WindowHelper.GetCursorPos(out var pt)) return;
        var dx = pt.X - _dragStartCursor.X;
        var dy = pt.Y - _dragStartCursor.Y;
        _appWindow.Move(new PointInt32(_dragStartWindowPos.X + dx, _dragStartWindowPos.Y + dy));
    }

    private void Header_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDragging) return;
        _isDragging = false;
        if (sender is UIElement el)
        {
            el.ReleasePointerCapture(e.Pointer);
        }
    }
}
