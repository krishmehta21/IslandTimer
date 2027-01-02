# IslandDesk — Implementation Plan

> **Codename:** `IslandDesk` (original product, original assets & tokens; inspired by the functional/visual language in `EMBER-RECREATION-SPEC.md`).
> **Status:** Awaiting user approval before writing code.

---

## 0. Environment & Prerequisites Check

Checked on the current machine (`win-x64`):
- **Present:** `.NET 8.0.18` / `8.0.21` Desktop & Core runtimes (`C:\Program Files\dotnet\dotnet.exe`).
- **Missing:** `.NET 8 SDK` (`dotnet --list-sdks` currently returns none).
- **Action on approval:** Install `.NET 8 SDK` (e.g. via `winget install Microsoft.DotNet.SDK.8`) and verify `Microsoft.WindowsAppSDK` NuGet restore + WinUI 3 unpackaged/packaged build works before starting M1.

---

## 1. Solution & Project Layout

All source code will live under `src/` in `IslandDesk.sln`:

| Project | Type | Responsibility |
|---|---|---|
| `IslandDesk.Core` | Class Library (`net8.0`) | Domain models, `IWidget`, `IIslandReadingProvider`, `IEventBus`, `ISettingsService`, `IThemeService`, `IReadingScheduler`, typed events, settings schema. **Zero Windows/UI APIs.** |
| `IslandDesk.Platform.Windows` | Class Library (`net8.0-windows10.0.22621.0`) | Isolated Win32/WinRT interop: taskbar hide/show, per-monitor DPI, fullscreen detection, global hotkeys (`Ctrl+Alt+W`, `Ctrl+Alt+H`), GSMTC media session, CoreAudio volume, battery status, startup registry/task. |
| `IslandDesk.Theming` | WinUI 3 Class Library (`net8.0-windows10.0.22621.0`) | Design tokens (`ThemeTokens`: colors, radii 18–24px, spacing, typography, motion durations), dark glass default, live accent/motion switching, glass/acrylic backdrop helpers. |
| `IslandDesk.Storage` | Class Library (`net8.0`) | Versioned JSON settings with migrations, live reload, export/import; SQLite (tasks/metadata) + plain-text `.txt` notes storage; DPAPI/encrypted secrets helper for future clipboard/texts. |
| `IslandDesk.Widgets.NowPlaying` | WinUI 3 Class Library | Free widget #1: cover art, title/artist/album, seek bar, prev/play-pause/next, volume slider. |
| `IslandDesk.Widgets.NotesTasks` | WinUI 3 Class Library | Free widget #2: autosaving plain-text `.txt` notes + tasks with reminders, snooze (`+10 min`), and Island due-task notification. |
| `IslandDesk.Widgets.Calculator` | WinUI 3 Class Library | Free widget #3: typed expression + keypad, expression history beside result, operator chaining. |
| `IslandDesk.Watchdog` | Console/Win32 App (`net8.0-windows10.0.22621.0`) | Lightweight out-of-process helper that monitors `IslandDesk.App` PID and restores the Windows taskbar if the main process crashes or is force-killed. |
| `IslandDesk.App` | WinUI 3 App (`net8.0-windows10.0.22621.0`) | Composition root (DI), tray icon, Island pill window, Hub window, Pinned widget window host, Settings window, lifecycle & crash-safe shutdown. |
| `IslandDesk.Tests` | xUnit Test Project (`net8.0`) | Unit tests for `Core` (event bus, scheduler, widget registry), `Storage` (settings migrations, notes/tasks), and widget logic (calculator evaluator, task reminders). |

---

## 2. Phase 1 Milestones (Build Only Phase 1 First)

### M1 — Solution Skeleton, Core, Storage & Theming
- Create `IslandDesk.sln` and all Phase 1 projects with `TreatWarningsAsErrors` enabled.
- Implement `IslandDesk.Core`:
  - `IWidget`, `WidgetMetadata`, `IWidgetRegistry`
  - `IIslandReadingProvider`, `ReadingValue`, `IReadingScheduler` (coalesced timer loop)
  - `IEventBus` (typed pub/sub: `MediaChangedEvent`, `VolumeChangedEvent`, `BatteryChangedEvent`, `TaskDueEvent`, `ThemeChangedEvent`, `SettingsChangedEvent`)
  - `AppSettings` (versioned schema v1, per-widget settings dictionary)
- Implement `IslandDesk.Storage`:
  - JSON settings load/save/migrate/export/import with atomic write & live-reload notification
  - Plain-text notes repository + SQLite task store
- Implement `IslandDesk.Theming`:
  - Dark translucent glass default tokens (`#17141D`–`#211C2B` base, 1px light border, 18–24px radii, tabular hero numbers, muted uppercase labels)
  - Accent color presets + motion level (`Off`, `Calm`, `Normal`, `Lively`)

### M2 — Windows Platform Layer & Taskbar Watchdog
- Prototype & verify Win32/WinRT APIs in `IslandDesk.Platform.Windows`:
  - Taskbar hide/show across all monitors (`Shell_TrayWnd`, `Shell_SecondaryTrayWnd`)
  - `IslandDesk.Watchdog` process spawned with parent PID; restores taskbar on abnormal exit
  - Per-monitor DPI & display bounds enumeration
  - Fullscreen app/game detection (`SHQueryUserNotificationState` / foreground window rect check)
  - Global hotkeys (`Ctrl+Alt+W` Hub, `Ctrl+Alt+H` Island hide/show)
  - Windows GSMTC (`GlobalSystemMediaTransportControlsSessionManager`) for track info, cover art, play/pause/next/prev/seek
  - CoreAudio (`IAudioEndpointVolume`) for master volume read/set
  - Battery status (`GetSystemPowerStatus`)
  - Start with Windows toggle (`HKCU\...\Run`)

### M3 — Island Pill Window
- Borderless, always-on-top, tool-window (`WS_EX_TOOLWINDOW` / no Alt+Tab clutter), per-monitor DPI aware, rounded full-pill (~38px height) top-center window.
- Coalesced readings: Clock, Battery %, Volume, Now Playing (title/artist + GPU-composited animated equalizer bars).
- Click reading → compact dropdown card (e.g., volume slider, power summary, media mini-controls); click song → opens Hub to Now Playing.
- Fullscreen step-aside behavior + `Ctrl+Alt+H` manual hide/show.
- Target budget: **< 50 MB RAM, < 1% CPU** when only Island is active.

### M4 — Hub Window (`Ctrl+Alt+W` / Island Click)
- Rounded dark glass surface (~20px radius, 1px subtle border).
- Top readings strip (live readings from `IIslandReadingProvider`).
- Two-row monochrome widget icon rail (active widget highlighted in rounded square) + utility buttons (taskbar toggle, settings, close).
- Search box filtering registered widgets dynamically by title/keywords.
- Content area hosting the active `IWidget` view (lazy-created on activate, disposed on deactivate).

### M5 — Three Free Widgets
1. **Now Playing (`IslandDesk.Widgets.NowPlaying`):** Album cover (decoded at display size, LRU cached), title/artist/album, seek bar with elapsed/total tabular timestamps, prev/play-pause/next, volume slider + %.
2. **Notes & Tasks (`IslandDesk.Widgets.NotesTasks`):**
   - Notes tab: autosave while typing to individual `.txt` files, open folder button, search, delete to Recycle Bin.
   - Tasks tab: add with Enter, paste list, check off, clear done, reminders (1h, tonight, tomorrow, custom), `+10 min` snooze, publishes `TaskDueEvent` to Island.
3. **Calculator (`IslandDesk.Widgets.Calculator`):** Typed expression + clickable keypad, expression shown beside tabular result, chain next operator from result.

### M6 — Pinned Widget Windows
- Pop-out any registered `IWidget` into its own borderless glass window.
- Header bar: icon + title left; settings gear, always-on-top pin toggle, collapse, close right.
- Drag to move, corner resize (60–200% scale), snap to screen edges/corners.
- Remember pinned state & position per monitor in settings.

### M7 — Settings Window & Quality Gates
- Settings UI:
  - Island: size (`Compact`/`Normal`/`Large`), position, readings order & visibility, hide-taskbar switch.
  - Appearance: accent color, motion level (`Off`/`Calm`/`Normal`/`Lively`).
  - General: start with Windows, export/import settings, reset settings (preserving notes/tasks).
- Quality gates:
  - Zero compiler warnings (`TreatWarningsAsErrors=true`)
  - Unit tests passing in `IslandDesk.Tests`
  - `TESTING.md` manual verification checklist
  - `README.md` (build/run instructions) & `CHANGELOG.md` updated
  - Measure and report idle RAM and CPU numbers

---

## 3. Later Phases (Designed For, Not Built in Phase 1)
- **Phase 2:** Timer/Stopwatch/Focus, Calendar, Weather, System/Health widgets.
- **Phase 3:** Network, Bluetooth, Displays, Quick Launch, Shelf drag targets, Notifications.
- **Phase 4:** Live wallpaper engine (DirectX/Direct2D shader surface), Game overlay (ETW/PresentMon), Crosshair, Sessions.
- **Phase 5:** Phone texts (Bluetooth MAP/PBAP), Voice memos, Cue card, Licensing & localization.

---

## 4. Verification Plan
1. `dotnet build src/IslandDesk.sln -c Release` → 0 warnings, 0 errors.
2. `dotnet test src/IslandDesk.sln -c Release` → all `IslandDesk.Tests` pass.
3. Launch `IslandDesk.App`: verify Island pill idle RAM (<50 MB) and CPU (<1%), test taskbar hide + kill process to verify `IslandDesk.Watchdog` restores taskbar.
4. Execute full manual checklist in `TESTING.md` (Hub `Ctrl+Alt+W`, all 3 widgets, pinned window drag/snap/reload, settings live reload).
