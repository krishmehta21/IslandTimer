using System.Diagnostics;
using IslandDesk.App.Helpers;
using IslandDesk.Core.Events;
using IslandDesk.Core.Settings;
using IslandDesk.Platform.Windows;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.Storage.Pickers;

namespace IslandDesk.App;

public sealed partial class DockWindow : Window
{
    private readonly ISettingsService _settingsService;
    private readonly WindowInteropService _windowInterop;
    private readonly AppWindow _appWindow;
    private readonly IntPtr _hwnd;
    private readonly List<IDisposable> _subscriptions = [];
    private bool _isFullscreenPaused;

    public DockWindow(
        ISettingsService settingsService,
        WindowInteropService windowInterop,
        IEventBus eventBus)
    {
        _settingsService = settingsService;
        _windowInterop = windowInterop;

        InitializeComponent();

        _hwnd = WindowHelper.GetHwnd(this);
        _appWindow = WindowHelper.GetAppWindow(this);
        WindowHelper.ConfigureBorderless(_appWindow);
        WindowHelper.StripWin32Frame(_hwnd);

        _windowInterop.ConfigureOverlayWindow(
            _hwnd,
            alwaysOnTop: true,
            toolWindow: true,
            noActivate: true,
            excludeFromCapture: settingsService.Current.General.ExcludeFromCapture);

        _subscriptions.Add(eventBus.Subscribe<SettingsChangedEvent>(_ => DispatcherQueue.TryEnqueue(ApplyDockSettings)));
        _subscriptions.Add(eventBus.Subscribe<FullscreenStateChangedEvent>(evt => DispatcherQueue.TryEnqueue(() =>
        {
            _isFullscreenPaused = evt.IsFullscreen;
            UpdateVisibility();
        })));

        Closed += (_, _) =>
        {
            foreach (var sub in _subscriptions) sub.Dispose();
            _subscriptions.Clear();
        };

        ApplyDockSettings();
    }

    private void ApplyDockSettings()
    {
        var dock = _settingsService.Current.Dock;
        var isVertical = dock.Edge is "Left" or "Right";
        DockItemsPanel.Orientation = isVertical ? Orientation.Vertical : Orientation.Horizontal;
        RebuildItems(dock);
        PositionOnPrimaryMonitor(dock);
        UpdateVisibility();
    }

    private void RebuildItems(DockSettings dock)
    {
        DockItemsPanel.Children.Clear();
        var size = Math.Clamp(dock.IconSize, 32, 64);

        foreach (var path in dock.PinnedAppPaths)
        {
            var label = Path.GetFileNameWithoutExtension(path);
            var btn = CreateIconButton("\uE737", label, size, dock.Magnification);
            btn.Click += (_, _) => LaunchApp(path);
            btn.RightTapped += async (_, e) =>
            {
                e.Handled = true;
                await _settingsService.UpdateAsync(s => s.Dock.PinnedAppPaths.Remove(path));
            };
            DockItemsPanel.Children.Add(btn);
        }

        var addBtn = CreateIconButton("\uE710", "Pin app", size, dock.Magnification);
        addBtn.Click += async (_, _) => await BrowseAndPinAppAsync();
        DockItemsPanel.Children.Add(addBtn);
    }

    private Button CreateIconButton(string glyph, string tooltip, int size, double magnification)
    {
        var scale = new ScaleTransform { ScaleX = 1.0, ScaleY = 1.0 };
        var btn = new Button
        {
            Width = size,
            Height = size,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(Math.Max(10, size / 3.5)),
            Background = Application.Current.Resources["IslandCardBrush"] as Brush,
            BorderBrush = Application.Current.Resources["IslandBorderBrush"] as Brush,
            BorderThickness = new Thickness(1),
            RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5),
            RenderTransform = scale,
            Content = new FontIcon
            {
                Glyph = glyph,
                FontSize = Math.Max(14, size * 0.42),
                Foreground = Application.Current.Resources["IslandTextPrimaryBrush"] as Brush
            }
        };
        ToolTipService.SetToolTip(btn, tooltip);

        var mag = Math.Clamp(magnification, 1.0, 1.8);
        btn.PointerEntered += (_, _) => { scale.ScaleX = mag; scale.ScaleY = mag; };
        btn.PointerExited += (_, _) => { scale.ScaleX = 1.0; scale.ScaleY = 1.0; };
        return btn;
    }

    private void PositionOnPrimaryMonitor(DockSettings dock)
    {
        var monitors = _windowInterop.GetAllMonitors();
        var mon = monitors.Count > 0 ? monitors[0] : new MonitorBounds("DISPLAY1", 0, 0, 1920, 1080, 96);
        var count = Math.Max(1, _settingsService.Current.Dock.PinnedAppPaths.Count + 1);
        var itemSpan = Math.Clamp(dock.IconSize, 32, 64) + 8;

        int w, h, x, y;
        var margin = WindowHelper.ScaleDip(_hwnd, 14);
        if (dock.Edge is "Left" or "Right")
        {
            w = WindowHelper.ScaleDip(_hwnd, Math.Clamp(dock.IconSize, 32, 64) + 38);
            h = WindowHelper.ScaleDip(_hwnd, count * itemSpan + 36);
            x = dock.Edge == "Left" ? mon.Left + margin : mon.Left + mon.Width - w - margin;
            y = mon.Top + (mon.Height - h) / 2;
        }
        else
        {
            w = WindowHelper.ScaleDip(_hwnd, count * itemSpan + 36);
            h = WindowHelper.ScaleDip(_hwnd, Math.Clamp(dock.IconSize, 32, 64) + 38);
            x = mon.Left + (mon.Width - w) / 2;
            y = mon.Top + mon.Height - h - margin;
        }

        _appWindow.MoveAndResize(new RectInt32(x, y, w, h));
    }

    private void UpdateVisibility()
    {
        var shouldShow = _settingsService.Current.Dock.Enabled && !_isFullscreenPaused;
        if (shouldShow) _appWindow.Show();
        else _appWindow.Hide();
    }

    private async Task BrowseAndPinAppAsync()
    {
        var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.Desktop };
        picker.FileTypeFilter.Add(".exe");
        picker.FileTypeFilter.Add(".lnk");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, _hwnd);
        var file = await picker.PickSingleFileAsync();
        if (file is null) return;

        await _settingsService.UpdateAsync(s =>
        {
            if (!s.Dock.PinnedAppPaths.Contains(file.Path, StringComparer.OrdinalIgnoreCase))
            {
                s.Dock.PinnedAppPaths.Add(file.Path);
            }
        });
    }

    private static void LaunchApp(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch { }
    }
}
