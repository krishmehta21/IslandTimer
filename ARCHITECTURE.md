# IslandDesk — Architecture

## 1. Design Principles

1. **Strict Layering & Zero Circular Dependencies:** Domain contracts live in `IslandDesk.Core` with zero Windows/WinUI references. Widgets never reference each other directly.
2. **Plugin-First Extensibility:** Adding a new widget = creating a `IslandDesk.Widgets.<Name>` project implementing `IWidget` and registering it in `IslandDesk.App`. Hub, Island, and Pinned Windows render any registered widget without modification.
3. **Coalesced Background Work:** No per-widget polling timers. `IReadingScheduler` runs a single coalesced loop dispatching `IIslandReadingProvider` updates based on each provider's interval and visibility.
4. **Performance Budget:** Island-only idle target **< 50 MB RAM** and **< 1% CPU**. Widget views are lazy-loaded on activation and disposed on deactivation. Animations are GPU-composited and paused when hidden, fullscreen, or on battery saver.
5. **Windows Safety:** Taskbar hiding is guarded by an out-of-process `IslandDesk.Watchdog` executable that restores the taskbar if `IslandDesk.App` exits abnormally. No admin rights required; no game process injection.
6. **Local-Only Privacy:** All data stays on disk (JSON settings, SQLite tasks/metadata, plain-text `.txt` notes). No telemetry or account required.

---

## 2. Project Dependency Graph

```text
                  ┌──────────────────────┐
                  │    IslandDesk.App    │  (Composition Root, Shell, Windows)
                  └──────────┬───────────┘
         ┌───────────────────┼───────────────────┬────────────────────┐
         ▼                   ▼                   ▼                    ▼
┌─────────────────┐ ┌─────────────────┐ ┌─────────────────┐  ┌──────────────────┐
│IslandDesk.Widgets│ │IslandDesk.Theming│ │IslandDesk.Storage│  │IslandDesk.Platform│
│  (NowPlaying,   │ │ (Design Tokens, │ │ (JSON Settings, │  │    .Windows       │
│  NotesTasks,    │ │  Glass, Motion) │ │  SQLite, Notes) │  │ (Win32 / WinRT)   │
│  Calculator)    │ └────────┬────────┘ └────────┬────────┘  └────────┬─────────┘
└────────┬────────┘          │                   │                    │
         └───────────────────┴───────────────────┴────────────────────┘
                                       │
                                       ▼
                             ┌──────────────────┐
                             │  IslandDesk.Core │  (Contracts, Events, Models)
                             └──────────────────┘
```

*(Plus `IslandDesk.Watchdog` as a standalone helper executable launched by `IslandDesk.App`, and `IslandDesk.Tests` referencing `Core`, `Storage`, and widget logic assemblies.)*

---

## 3. Core Contracts (`IslandDesk.Core`)

### 3.1 Widget Plugin Contract
```csharp
public interface IWidget
{
    string Id { get; }
    string Title { get; }
    string IconGlyph { get; }
    string[] SearchKeywords { get; }
    IWidgetSettingsSchema? SettingsSchema { get; }

    object CreateView();
    void OnActivate();
    void OnDeactivate();
}
```
- `IWidgetRegistry` holds all registered `IWidget` descriptors in user-configured order and supports keyword filtering for Hub search.
- `CreateView()` returns the WinUI `UIElement` lazily; `OnDeactivate()` releases transient subscriptions/resources.

### 3.2 Island Reading Providers
```csharp
public interface IIslandReadingProvider
{
    string Id { get; }
    TimeSpan Interval { get; }
    int Priority { get; }
    ReadingValue? Current { get; }

    Task<ReadingValue?> PollAsync(CancellationToken ct);
    void OnClick();
}
```
- `IReadingScheduler` tracks next-due timestamps per provider and coalesces ticks into a single timer, skipping inactive/hidden providers.

### 3.3 Typed Event Bus
```csharp
public interface IEventBus
{
    IDisposable Subscribe<TEvent>(Action<TEvent> handler);
    void Publish<TEvent>(TEvent evt);
}
```
- Key Phase 1 events: `MediaChangedEvent`, `VolumeChangedEvent`, `BatteryChangedEvent`, `TaskDueEvent`, `ThemeChangedEvent`, `SettingsChangedEvent`, `NavigateWidgetEvent`.

---

## 4. Windows Platform & Safety (`IslandDesk.Platform.Windows` + `IslandDesk.Watchdog`)

- **Taskbar Management:** Uses `FindWindow("Shell_TrayWnd", null)` and `FindWindowEx` for `"Shell_SecondaryTrayWnd"` with `ShowWindow(SW_HIDE / SW_SHOW)`.
- **Watchdog Helper:** `IslandDesk.App` launches `IslandDesk.Watchdog.exe <parentPid>` on startup when taskbar hiding is enabled. `Watchdog` waits on the parent process handle (`Process.WaitForExit`); if the parent exits without signaling a clean-shutdown named event/mutex, `Watchdog` immediately restores all taskbars and exits.
- **Fullscreen Detection:** Checks foreground window bounds against monitor bounds (excluding desktop/shell windows) + `SHQueryUserNotificationState` so the Island steps aside during fullscreen video or games.
- **Media & Audio:** Uses `GlobalSystemMediaTransportControlsSessionManager` (WinRT) for media metadata, cover art streams, and transport controls; `IMMDeviceEnumerator` / `IAudioEndpointVolume` (COM) for master volume.

---

## 5. Theming & Visual System (`IslandDesk.Theming`)

- All colors, corner radii, spacing, typography, and motion durations are defined as `ThemeTokens` and bound via `ResourceDictionary` keys—no hard-coded colors in widgets.
- **Default Dark Glass Tokens:**
  - Surface: `#E017141D` (translucent plum-charcoal) with Acrylic/Mica backdrop where supported
  - Card Surface: `#26FFFFFF` / `#1AFFFFFF` subtle layering
  - Border: `1px` `#28FFFFFF`
  - Radii: Island = pill (`Height / 2`), Hub/Pinned Window = `20px`, Inner Cards = `14px`
  - Typography: `Segoe UI Variable`, tabular figures for clocks/counters/timers, uppercase muted `11px` labels
- Switching accent or motion level updates `ThemeTokens` and publishes `ThemeChangedEvent` with zero restart.

---

## 6. Storage & Privacy (`IslandDesk.Storage`)

- Base data directory: `%LocalAppData%\IslandDesk\`
  - `settings.json`: versioned schema (`SchemaVersion = 1`) with automatic forward migration and atomic temp-file swap.
  - `Notes\`: plain-text `.txt` files (one per note, autosaved).
  - `islanddesk.db`: SQLite database for tasks, reminder timestamps, and pinned window monitor layouts.
- Export/Import writes/reads `settings.json` cleanly without touching user notes/tasks.
