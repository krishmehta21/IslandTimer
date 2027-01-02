using IslandDesk.App.Helpers;
using IslandDesk.Core.Events;
using IslandDesk.Core.Settings;
using IslandDesk.Core.Widgets;
using IslandDesk.Platform.Windows;
using IslandDesk.Theming;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace IslandDesk.App;

public sealed partial class PinnedWidgetWindow : Window
{
    private readonly IWidget _widget;
    private readonly ISettingsService _settingsService;
    private readonly WindowInteropService _windowInterop;
    private readonly Action? _onOpenSettings;
    private readonly GlassBackdropHelper _backdrop = new();
    private readonly AppWindow _appWindow;
    private readonly IntPtr _hwnd;
    private readonly IDisposable _foregroundHook;
    private readonly HashSet<IntPtr> _ownHwndSet;

    private bool _alwaysOnTop = false;
    private bool _isCollapsed;
    private double _expandedHeight = 420;
    private bool _isDragging;
    private bool _isResizing;
    private WindowHelper.PointInt32Native _startCursor;
    private PointInt32 _startPos;
    private SizeInt32 _startSize;

    public PinnedWidgetWindow(
        IWidget widget,
        ISettingsService settingsService,
        WindowInteropService windowInterop,
        IEventBus eventBus,
        PinnedWindowState? savedState,
        Action? onOpenSettings = null)
    {
        _widget = widget;
        _settingsService = settingsService;
        _windowInterop = windowInterop;
        _onOpenSettings = onOpenSettings;

        InitializeComponent();

        _hwnd = WindowHelper.GetHwnd(this);
        _ownHwndSet = [_hwnd];
        _appWindow = WindowHelper.GetAppWindow(this);
        WindowHelper.ConfigureBorderless(_appWindow);
        WindowHelper.ApplyDwmRoundCorners(_hwnd);

        var settings = _settingsService.Current;
        var tint = string.Equals(settings.Theme.ThemeId, "oled-black", StringComparison.OrdinalIgnoreCase)
            ? "#000000"
            : "#17141D";
        _backdrop.TryAttach(this, tint);

        WidgetIcon.Glyph = widget.IconGlyph;
        WidgetTitleText.Text = widget.Title;
        WidgetPresenter.Content = widget.CreateView();
        widget.OnActivate();

        var monitors = _windowInterop.GetAllMonitors();
        var primary = monitors.Count > 0 ? monitors[0] : new MonitorBounds("DISPLAY1", 0, 0, 1920, 1080, 96);

        var minW = WindowHelper.ScaleDip(_hwnd, 240);
        var minH = WindowHelper.ScaleDip(_hwnd, 200);
        var collapsedH = WindowHelper.ScaleDip(_hwnd, 52);
        var defaultW = WindowHelper.ScaleDip(_hwnd, 360);
        var defaultH = WindowHelper.ScaleDip(_hwnd, 420);
        var marginX = WindowHelper.ScaleDip(_hwnd, 24);
        var marginY = WindowHelper.ScaleDip(_hwnd, 68);

        var w = savedState is not null && savedState.Width >= minW ? (int)savedState.Width : defaultW;
        var h = savedState is not null && savedState.Height >= minH ? (int)savedState.Height : defaultH;
        _expandedHeight = h;

        var x = savedState is not null && savedState.X != 0 ? (int)savedState.X : primary.Left + primary.Width - w - marginX;
        var y = savedState is not null && savedState.Y != 0 ? (int)savedState.Y : primary.Top + marginY;

        _alwaysOnTop = savedState?.AlwaysOnTop ?? false;
        _isCollapsed = savedState?.IsCollapsed ?? false;

        _appWindow.MoveAndResize(new RectInt32(x, y, w, _isCollapsed ? collapsedH : h));
        _windowInterop.ConfigureOverlayWindow(
            _hwnd,
            alwaysOnTop: _alwaysOnTop,
            toolWindow: true,
            noActivate: false,
            excludeFromCapture: settings.General.ExcludeFromCapture);

        ApplyCollapseVisual();
        ApplyPinVisual();

        eventBus.Subscribe<ThemeChangedEvent>(evt => DispatcherQueue.TryEnqueue(() =>
        {
            var t = string.Equals(evt.Theme.ThemeId, "oled-black", StringComparison.OrdinalIgnoreCase)
                ? "#000000"
                : "#17141D";
            _backdrop.UpdateTint(t);
        }));

        _foregroundHook = _windowInterop.SubscribeForegroundChanged(_ =>
            DispatcherQueue.TryEnqueue(HandleForegroundChanged));

        Closed += (_, _) =>
        {
            _foregroundHook.Dispose();
            _widget.OnDeactivate();
            _backdrop.Dispose();
        };

        _ = PersistStateAsync();
    }

    private void PinTop_Click(object sender, RoutedEventArgs e)
    {
        _alwaysOnTop = !_alwaysOnTop;
        _windowInterop.SetAlwaysOnTop(_hwnd, _alwaysOnTop);
        ApplyPinVisual();
        _ = PersistStateAsync();
    }

    private void Collapse_Click(object sender, RoutedEventArgs e)
    {
        _isCollapsed = !_isCollapsed;
        var minExpandedH = WindowHelper.ScaleDip(_hwnd, 220);
        var collapsedH = WindowHelper.ScaleDip(_hwnd, 52);
        if (_isCollapsed)
        {
            _expandedHeight = Math.Max(minExpandedH, _appWindow.Size.Height);
            _appWindow.Resize(new SizeInt32(_appWindow.Size.Width, collapsedH));
        }
        else
        {
            _appWindow.Resize(new SizeInt32(_appWindow.Size.Width, (int)Math.Max(minExpandedH, _expandedHeight)));
        }

        ApplyCollapseVisual();
        if (!_isCollapsed)
        {
            WindowHelper.AnimateEntrance(ContentContainer, _settingsService.Current.Theme.Motion, 0.97f, -4f);
        }
        _ = PersistStateAsync();
    }

    private async void Close_Click(object sender, RoutedEventArgs e)
    {
        await _settingsService.UpdateAsync(s =>
        {
            s.PinnedWindows.RemoveAll(p => string.Equals(p.WidgetId, _widget.Id, StringComparison.OrdinalIgnoreCase));
        });
        Close();
    }

    private void HandleForegroundChanged()
    {
        if (_alwaysOnTop) return;
        if (_windowInterop.IsDesktopOrOwnWindowForeground(_ownHwndSet))
        {
            _windowInterop.BringAboveDesktop(_hwnd);
        }
        else
        {
            _windowInterop.SendToDesktopBottom(_hwnd);
        }
    }

    private void Gear_Click(object sender, RoutedEventArgs e) => _onOpenSettings?.Invoke();

    private void ApplyPinVisual()
    {
        PinTopIcon.Foreground = _alwaysOnTop
            ? (Brush)Application.Current.Resources["IslandAccentBrush"]
            : (Brush)Application.Current.Resources["IslandTextSecondaryBrush"];
        PinnedStatusText.Text = _alwaysOnTop ? "On Top" : "Floating";
    }

    private void ApplyCollapseVisual()
    {
        ContentContainer.Visibility = _isCollapsed ? Visibility.Collapsed : Visibility.Visible;
        CollapseIcon.Glyph = _isCollapsed ? "\uE70D" : "\uE70E";
    }

    private void Header_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (sender is UIElement el && WindowHelper.GetCursorPos(out var pt))
        {
            _isDragging = true;
            _startCursor = pt;
            _startPos = _appWindow.Position;
            el.CapturePointer(e.Pointer);
        }
    }

    private void Header_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDragging || !WindowHelper.GetCursorPos(out var pt)) return;
        var dx = pt.X - _startCursor.X;
        var dy = pt.Y - _startCursor.Y;
        _appWindow.Move(new PointInt32(_startPos.X + dx, _startPos.Y + dy));
    }

    private void Header_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDragging) return;
        _isDragging = false;
        if (sender is UIElement el) el.ReleasePointerCapture(e.Pointer);

        var pos = _appWindow.Position;
        var size = _appWindow.Size;
        var monitor = WindowHelper.FindMonitorForRect(_windowInterop, pos.X, pos.Y, size.Width, size.Height);
        var snapped = WindowHelper.SnapToMonitorEdges(monitor, pos.X, pos.Y, size.Width, size.Height);
        _appWindow.Move(snapped);
        _ = PersistStateAsync();
    }

    private void ResizeGrip_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_isCollapsed) return;
        if (sender is UIElement el && WindowHelper.GetCursorPos(out var pt))
        {
            _isResizing = true;
            _startCursor = pt;
            _startSize = _appWindow.Size;
            el.CapturePointer(e.Pointer);
        }
    }

    private void ResizeGrip_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isResizing || !WindowHelper.GetCursorPos(out var pt)) return;
        var dx = pt.X - _startCursor.X;
        var dy = pt.Y - _startCursor.Y;
        var minW = WindowHelper.ScaleDip(_hwnd, 260);
        var maxW = WindowHelper.ScaleDip(_hwnd, 760);
        var minH = WindowHelper.ScaleDip(_hwnd, 220);
        var maxH = WindowHelper.ScaleDip(_hwnd, 820);
        var w = Math.Clamp(_startSize.Width + dx, minW, maxW);
        var h = Math.Clamp(_startSize.Height + dy, minH, maxH);
        _expandedHeight = h;
        _appWindow.Resize(new SizeInt32(w, h));
    }

    private void ResizeGrip_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_isResizing) return;
        _isResizing = false;
        if (sender is UIElement el) el.ReleasePointerCapture(e.Pointer);
        _ = PersistStateAsync();
    }

    private Task PersistStateAsync()
    {
        var pos = _appWindow.Position;
        var size = _appWindow.Size;
        var monitor = WindowHelper.FindMonitorForRect(_windowInterop, pos.X, pos.Y, size.Width, size.Height);

        return _settingsService.UpdateAsync(s =>
        {
            var existing = s.PinnedWindows.FirstOrDefault(p =>
                string.Equals(p.WidgetId, _widget.Id, StringComparison.OrdinalIgnoreCase));

            if (existing is null)
            {
                existing = new PinnedWindowState { WidgetId = _widget.Id };
                s.PinnedWindows.Add(existing);
            }

            existing.MonitorId = monitor.DeviceName;
            existing.X = pos.X;
            existing.Y = pos.Y;
            existing.Width = size.Width;
            existing.Height = _isCollapsed ? _expandedHeight : size.Height;
            existing.AlwaysOnTop = _alwaysOnTop;
            existing.IsCollapsed = _isCollapsed;
        });
    }
}
