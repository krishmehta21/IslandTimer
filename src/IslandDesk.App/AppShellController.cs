using IslandDesk.App.Helpers;
using IslandDesk.Core.Events;
using IslandDesk.Core.Settings;
using IslandDesk.Core.Widgets;
using IslandDesk.Platform.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Dispatching;

namespace IslandDesk.App;

public sealed class AppShellController
{
    private readonly IServiceProvider _services;
    private readonly ISettingsService _settingsService;
    private readonly IWidgetRegistry _widgetRegistry;
    private readonly TaskbarService _taskbarService;
    private readonly WindowInteropService _windowInterop;
    private readonly IEventBus _eventBus;
    private readonly HashSet<IntPtr> _ownHandles = [];
    private readonly Dictionary<string, PinnedWidgetWindow> _pinnedWindows = new(StringComparer.OrdinalIgnoreCase);

    private DispatcherQueue? _dispatcherQueue;
    private WallpaperWindow? _wallpaperWindow;
    private DesktopCanvasWindow? _desktopCanvas;
    private HubWindow? _hubWindow;
    private LauncherWindow? _launcherWindow;
    private SettingsWindow? _settingsWindow;

    public IReadOnlySet<IntPtr> OwnWindowHandles => _ownHandles;

    public AppShellController(
        IServiceProvider services,
        ISettingsService settingsService,
        IWidgetRegistry widgetRegistry,
        TaskbarService taskbarService,
        WindowInteropService windowInterop,
        IEventBus eventBus)
    {
        _services = services;
        _settingsService = settingsService;
        _widgetRegistry = widgetRegistry;
        _taskbarService = taskbarService;
        _windowInterop = windowInterop;
        _eventBus = eventBus;

        _eventBus.Subscribe<NavigateWidgetEvent>(evt =>
        {
            _dispatcherQueue?.TryEnqueue(() => ShowHub(evt.WidgetId));
        });
    }

    public void Initialize(DispatcherQueue dispatcherQueue)
    {
        _dispatcherQueue = dispatcherQueue;

        _wallpaperWindow = _services.GetRequiredService<WallpaperWindow>();
        _ownHandles.Add(WindowHelper.GetHwnd(_wallpaperWindow));
        _wallpaperWindow.Activate();

        _desktopCanvas = _services.GetRequiredService<DesktopCanvasWindow>();
        var canvasHwnd = WindowHelper.GetHwnd(_desktopCanvas);
        _ownHandles.Add(canvasHwnd);
        _desktopCanvas.Activate();

        // G-P0-5: Ensure DesktopCanvas is strictly above Wallpaper from frame 1.
        EnforceZOrder();

        // Restore any previously pinned widgets on the desktop canvas.
        foreach (var state in _settingsService.Current.PinnedWindows.ToList())
        {
            if (_widgetRegistry.GetById(state.WidgetId) is { } widget)
            {
                _desktopCanvas.AddOrFocusWidgetCard(widget, state);
            }
        }
    }

    public void EnforceZOrder(bool? isDesktopOverride = null)
    {
        if (_desktopCanvas is null) return;
        var canvasHwnd = WindowHelper.GetHwnd(_desktopCanvas);
        var isDesktop = isDesktopOverride ?? _windowInterop.IsDesktopOrOwnWindowForeground(_ownHandles);

        if (isDesktop)
        {
            _windowInterop.BringAboveDesktop(canvasHwnd);
        }
        else
        {
            _windowInterop.SendToDesktopBottom(canvasHwnd);
        }

        // Wallpaper is ALWAYS strictly below DesktopCanvas.
        if (_wallpaperWindow is not null)
        {
            _wallpaperWindow.SyncZOrder(canvasHwnd, isDesktop);
        }

        // Hub is strictly above DesktopCanvas (never behind Wallpaper, never HWND_TOPMOST over other apps).
        if (_hubWindow is { Visible: true })
        {
            var hubHwnd = WindowHelper.GetHwnd(_hubWindow);
            if (isDesktop)
            {
                _windowInterop.BringAboveDesktop(hubHwnd);
            }
            else
            {
                _windowInterop.SendToDesktopBottom(hubHwnd);
            }
            // Re-anchor DesktopCanvas directly below Hub and Wallpaper directly below DesktopCanvas.
            _windowInterop.PlaceBelowWindow(canvasHwnd, hubHwnd);
            if (_wallpaperWindow is not null)
            {
                _wallpaperWindow.SyncZOrder(canvasHwnd, isDesktop);
            }
        }
    }

    public void SyncWallpaperZOrder(IntPtr canvasHwnd, bool isDesktopForeground)
    {
        EnforceZOrder(isDesktopForeground);
    }

    public void HandleDisplayChanged()
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            _wallpaperWindow?.HandleDisplayChanged();
            _desktopCanvas?.HandleDisplayChanged();
            if (_desktopCanvas is not null)
            {
                var canvasHwnd = WindowHelper.GetHwnd(_desktopCanvas);
                var isDesktop = _windowInterop.IsDesktopOrOwnWindowForeground(_ownHandles);
                SyncWallpaperZOrder(canvasHwnd, isDesktop);
            }
        });
    }

    public void HandleSystemPauseChanged(bool paused)
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            _wallpaperWindow?.SetSystemPaused(paused);
            _desktopCanvas?.SetSystemPaused(paused);
            if (!paused && _desktopCanvas is not null)
            {
                var canvasHwnd = WindowHelper.GetHwnd(_desktopCanvas);
                var isDesktop = _windowInterop.IsDesktopOrOwnWindowForeground(_ownHandles);
                SyncWallpaperZOrder(canvasHwnd, isDesktop);
            }
        });
    }

    public void HandleTaskbarCreated()
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            if (_settingsService.Current.Island.HideTaskbar)
            {
                _taskbarService.SetTaskbarVisible(false);
            }
        });
    }

    public void ToggleHub()
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            if (_hubWindow is null)
            {
                _hubWindow = _services.GetRequiredService<HubWindow>();
                _ownHandles.Add(WindowHelper.GetHwnd(_hubWindow));
                _hubWindow.Closed += (_, _) =>
                {
                    if (_hubWindow is not null)
                    {
                        _ownHandles.Remove(WindowHelper.GetHwnd(_hubWindow));
                        _hubWindow = null;
                    }
                };
                _hubWindow.Activate();
                EnforceZOrder(true);
                return;
            }

            if (_hubWindow.Visible)
            {
                _hubWindow.HideHub();
                EnforceZOrder();
            }
            else
            {
                _hubWindow.ShowHub();
                EnforceZOrder(true);
            }
        });
    }

    public void ShowHub(string? widgetId = null)
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            if (_hubWindow is null)
            {
                _hubWindow = _services.GetRequiredService<HubWindow>();
                _ownHandles.Add(WindowHelper.GetHwnd(_hubWindow));
                _hubWindow.Closed += (_, _) =>
                {
                    if (_hubWindow is not null)
                    {
                        _ownHandles.Remove(WindowHelper.GetHwnd(_hubWindow));
                        _hubWindow = null;
                    }
                };
                _hubWindow.Activate();
            }
            else
            {
                _hubWindow.ShowHub();
            }

            EnforceZOrder(true);

            if (!string.IsNullOrWhiteSpace(widgetId))
            {
                _hubWindow.SelectWidget(widgetId);
            }
        });
    }

    public void ToggleIsland()
    {
        _dispatcherQueue?.TryEnqueue(() => _desktopCanvas?.ToggleIslandVisibility());
    }

    public void ToggleLauncher()
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            if (_launcherWindow is null)
            {
                _launcherWindow = _services.GetRequiredService<LauncherWindow>();
                _ownHandles.Add(WindowHelper.GetHwnd(_launcherWindow));
                _launcherWindow.Closed += (_, _) =>
                {
                    if (_launcherWindow is not null)
                    {
                        _ownHandles.Remove(WindowHelper.GetHwnd(_launcherWindow));
                        _launcherWindow = null;
                    }
                };
                _launcherWindow.ShowLauncher();
                return;
            }

            _launcherWindow.ToggleLauncher();
        });
    }

    public void ShowSettings()
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            if (_settingsWindow is null)
            {
                _settingsWindow = _services.GetRequiredService<SettingsWindow>();
                _ownHandles.Add(WindowHelper.GetHwnd(_settingsWindow));
                _settingsWindow.Closed += (_, _) =>
                {
                    if (_settingsWindow is not null)
                    {
                        _ownHandles.Remove(WindowHelper.GetHwnd(_settingsWindow));
                        _settingsWindow = null;
                    }
                };
                _settingsWindow.BringToFront();
            }
            else
            {
                _settingsWindow.BringToFront();
            }
        });
    }

    public void PinWidget(IWidget widget)
    {
        _dispatcherQueue?.TryEnqueue(() =>
        {
            if (_desktopCanvas is not null)
            {
                var saved = _settingsService.Current.PinnedWindows
                    .FirstOrDefault(p => string.Equals(p.WidgetId, widget.Id, StringComparison.OrdinalIgnoreCase));
                _desktopCanvas.AddOrFocusWidgetCard(widget, saved);
                return;
            }

            if (_pinnedWindows.TryGetValue(widget.Id, out var existing))
            {
                existing.Activate();
                return;
            }

            var fallbackSaved = _settingsService.Current.PinnedWindows
                .FirstOrDefault(p => string.Equals(p.WidgetId, widget.Id, StringComparison.OrdinalIgnoreCase));

            OpenPinnedWidget(widget, fallbackSaved);
        });
    }

    private void OpenPinnedWidget(IWidget widget, PinnedWindowState? saved)
    {
        var window = new PinnedWidgetWindow(
            widget,
            _settingsService,
            _services.GetRequiredService<WindowInteropService>(),
            _eventBus,
            saved,
            ShowSettings);

        var hwnd = WindowHelper.GetHwnd(window);
        _ownHandles.Add(hwnd);
        _pinnedWindows[widget.Id] = window;

        window.Closed += (_, _) =>
        {
            _ownHandles.Remove(hwnd);
            _pinnedWindows.Remove(widget.Id);
        };

        window.Activate();
    }

    public async Task ToggleTaskbarAsync()
    {
        await _settingsService.UpdateAsync(s => s.Island.HideTaskbar = !s.Island.HideTaskbar);
        _taskbarService.SetTaskbarVisible(!_settingsService.Current.Island.HideTaskbar);
    }

    public void Shutdown()
    {
        try
        {
            foreach (var pinned in _pinnedWindows.Values.ToList())
            {
                try { pinned.Close(); } catch { }
            }
            _pinnedWindows.Clear();

            try { _settingsWindow?.Close(); } catch { }
            _settingsWindow = null;

            try { _launcherWindow?.Close(); } catch { }
            _launcherWindow = null;

            try { _hubWindow?.Close(); } catch { }
            _hubWindow = null;

            try { _desktopCanvas?.Close(); } catch { }
            _desktopCanvas = null;

            try { _wallpaperWindow?.Close(); } catch { }
            _wallpaperWindow = null;
        }
        finally
        {
            _ownHandles.Clear();
            _taskbarService.Dispose();
        }
    }
}
