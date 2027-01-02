using IslandDesk.App.Readings;
using IslandDesk.Core.Events;
using IslandDesk.Core.Readings;
using IslandDesk.Core.Services;
using IslandDesk.Core.Settings;
using IslandDesk.Core.Theming;
using IslandDesk.Core.Widgets;
using IslandDesk.Platform.Windows;
using IslandDesk.Storage;
using IslandDesk.Theming;
using IslandDesk.Widgets.Calculator;
using IslandDesk.Widgets.Calendar;
using IslandDesk.Widgets.Clipboard;
using IslandDesk.Widgets.Companion;
using IslandDesk.Widgets.HealthCheck;
using IslandDesk.Widgets.Network;
using IslandDesk.Widgets.NotesTasks;
using IslandDesk.Widgets.Notifications;
using IslandDesk.Widgets.NowPlaying;
using IslandDesk.Widgets.QuickLaunch;
using IslandDesk.Widgets.Shelf;
using IslandDesk.Widgets.System;
using IslandDesk.Widgets.Timer;
using IslandDesk.Widgets.Weather;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace IslandDesk.App;

public partial class App : Application
{
    private const uint VkW = 0x57;
    private const uint VkH = 0x48;

    private ServiceProvider? _services;
    private DispatcherQueue? _dispatcherQueue;

    public App()
    {
        InitializeComponent();
        UnhandledException += OnUnhandledException;
        AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();
        ProcessOptimizer.ApplyIdleEfficiencyProfile();
        _services = ConfigureServices();

        var settingsService = _services.GetRequiredService<ISettingsService>();
        await settingsService.LoadAsync();

        var eventBus = _services.GetRequiredService<IEventBus>();
        var themeService = _services.GetRequiredService<IThemeService>();

        eventBus.Subscribe<ThemeChangedEvent>(_ =>
        {
            _dispatcherQueue?.TryEnqueue(() => ApplyThemeTokensToAppResources(themeService.CurrentTokens));
        });

        eventBus.Subscribe<SettingsChangedEvent>(evt =>
        {
            themeService.ApplyTheme(evt.Settings.Theme);
        });

        themeService.ApplyTheme(settingsService.Current.Theme);
        ApplyThemeTokensToAppResources(themeService.CurrentTokens);

        var registry = _services.GetRequiredService<IWidgetRegistry>();
        foreach (var widget in _services.GetServices<IWidget>())
        {
            registry.Register(widget);
        }

        var taskbarService = _services.GetRequiredService<TaskbarService>();
        taskbarService.SetTaskbarVisible(!settingsService.Current.Island.HideTaskbar);

        var shell = _services.GetRequiredService<AppShellController>();
        shell.Initialize(_dispatcherQueue);

        var hotkeys = _services.GetRequiredService<HotkeyService>();
        hotkeys.RegisterCtrlAlt(VkW, () => shell.ToggleHub());
        hotkeys.RegisterCtrlAlt(VkH, () => shell.ToggleIsland());
        hotkeys.Register(HotkeyService.ModAlt, HotkeyService.VkSpace, () => shell.ToggleLauncher());
        hotkeys.Start();

        var tray = _services.GetRequiredService<TrayIconService>();
        tray.Start(
            onOpenHub: () => shell.ShowHub(),
            onToggleIsland: () => shell.ToggleIsland(),
            onSettings: () => shell.ShowSettings(),
            onQuit: () => _dispatcherQueue?.TryEnqueue(QuitApplication));

        var scheduler = _services.GetRequiredService<IReadingScheduler>();
        scheduler.Start();

        var sysWatcher = _services.GetRequiredService<SystemMessageWatcher>();
        sysWatcher.DisplayChanged += () => shell.HandleDisplayChanged();
        sysWatcher.TaskbarCreated += () => shell.HandleTaskbarCreated();
        sysWatcher.PowerSuspendedChanged += paused => shell.HandleSystemPauseChanged(paused);
        sysWatcher.SessionLockedChanged += locked => shell.HandleSystemPauseChanged(locked);
        sysWatcher.Start();

        // Trim startup allocations after initial window layout settles.
        _ = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
            ProcessOptimizer.TrimWorkingSet();
        });
    }

    private void QuitApplication()
    {
        try
        {
            _services?.GetService<AppShellController>()?.Shutdown();
            _services?.GetService<SystemMessageWatcher>()?.Dispose();
            _services?.GetService<LockKeyWatcher>()?.Dispose();
            _services?.GetService<BluetoothWatcher>()?.Dispose();
            _services?.GetService<TrayIconService>()?.Dispose();
            _services?.GetService<HotkeyService>()?.Dispose();
            _services?.GetService<IReadingScheduler>()?.Dispose();
            _services?.GetService<TaskbarService>()?.Dispose();
            _services?.GetService<AudioService>()?.Dispose();
            _services?.Dispose();
        }
        catch
        {
            // Best-effort cleanup before exit.
        }

        Exit();
        Environment.Exit(0);
    }

    private static ServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();

        // Core
        services.AddSingleton<IEventBus, EventBus>();
        services.AddSingleton<IWidgetRegistry, WidgetRegistry>();
        services.AddSingleton<IReadingScheduler, ReadingScheduler>();

        // Storage
        services.AddSingleton<ISettingsService, JsonSettingsService>();
        services.AddSingleton<PlainTextNotesRepository>();
        services.AddSingleton<SqliteTaskStore>();

        // Theming
        services.AddSingleton<IThemeService, ThemeService>();

        // Platform
        services.AddSingleton<AudioService>();
        services.AddSingleton<BatteryService>();
        services.AddSingleton<MediaSessionService>();
        services.AddSingleton<TaskbarService>();
        services.AddSingleton<WindowInteropService>();
        services.AddSingleton<HotkeyService>();
        services.AddSingleton<StartupService>();
        services.AddSingleton<TrayIconService>();
        services.AddSingleton<SystemMessageWatcher>();
        services.AddSingleton<LockKeyWatcher>();
        services.AddSingleton<BluetoothWatcher>();

        // Reading providers
        services.AddSingleton<IIslandReadingProvider, MediaReadingProvider>();
        services.AddSingleton<IIslandReadingProvider, BatteryReadingProvider>();
        services.AddSingleton<IIslandReadingProvider, VolumeReadingProvider>();
        services.AddSingleton<IIslandReadingProvider, ClockReadingProvider>();
        services.AddSingleton<IIslandReadingProvider, TaskDueReadingProvider>();

        // Widgets
        services.AddSingleton<IWidget, NowPlayingWidget>();
        services.AddSingleton<IWidget, NotesTasksWidget>();
        services.AddSingleton<IWidget, CalculatorWidget>();
        services.AddSingleton<IWidget, TimerWidget>();
        services.AddSingleton<IWidget, WeatherWidget>();
        services.AddSingleton<IWidget, CalendarWidget>();
        services.AddSingleton<IWidget, SystemWidget>();
        services.AddSingleton<IWidget, QuickLaunchWidget>();
        services.AddSingleton<IWidget, ShelfWidget>();
        services.AddSingleton<IWidget, ClipboardWidget>();
        services.AddSingleton<IWidget, NetworkWidget>();
        services.AddSingleton<IWidget, HealthCheckWidget>();
        services.AddSingleton<IWidget, NotificationsWidget>();
        services.AddSingleton<IWidget, CompanionWidget>();

        // Shell & Windows
        services.AddSingleton<AppShellController>();
        services.AddTransient<WallpaperWindow>();
        services.AddTransient<DesktopCanvasWindow>();
        services.AddTransient<IslandWindow>();
        services.AddTransient<HubWindow>();
        services.AddTransient<LauncherWindow>();
        services.AddTransient<SettingsWindow>();

        return services.BuildServiceProvider();
    }

    private void ApplyThemeTokensToAppResources(ThemeTokens tokens)
    {
        ThemeService.ApplyToResources(Resources, tokens);
    }

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        LogCrash("XamlUnhandledException", e.Exception);
        try
        {
            _services?.GetService<TaskbarService>()?.Dispose();
        }
        catch
        {
            // Best-effort taskbar restore.
        }
    }

    private static void LogCrash(string source, Exception? ex)
    {
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "IslandDesk");
            Directory.CreateDirectory(dir);
            var msg = $"[{DateTimeOffset.Now:O}] {source}: {ex}\r\n";
            File.AppendAllText(Path.Combine(dir, "crash.log"), msg);
        }
        catch
        {
            // Ignore logging failures.
        }
    }

    private void OnProcessExit(object? sender, EventArgs e)
    {
        try
        {
            _services?.GetService<SystemMessageWatcher>()?.Dispose();
            _services?.GetService<TrayIconService>()?.Dispose();
            _services?.GetService<HotkeyService>()?.Dispose();
            _services?.GetService<IReadingScheduler>()?.Dispose();
            _services?.GetService<TaskbarService>()?.Dispose();
            _services?.GetService<AudioService>()?.Dispose();
            _services?.Dispose();
        }
        catch
        {
            // Best-effort cleanup.
        }
    }
}
