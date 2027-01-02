# Tessera (IslandDesk)

A lightweight, native Windows 11/10 Dynamic Island-style desktop HUD, widget hub, and pinned widget system built with **.NET 8** and **WinUI 3** (Windows App SDK).

## Features (Phase 1)

- **Island Pill (`IslandWindow`)**: Top-center (or configurable edge) translucent glass pill (~38px tall) with live readings:
  - **Now Playing** (GSMTC media title + animated equalizer bars when playing)
  - **Battery** (% + charging/remaining state)
  - **Volume** (master CoreAudio volume + mute state)
  - **Clock** (current time)
  - **Inline Quick Card**: Click the pill to smoothly expand an inline quick card with media controls, volume slider, and Hub/Settings shortcuts.
  - **Desktop-Only Z-Order & Fullscreen Step-Aside**: Stays on the desktop layer behind active app windows (instant foreground tracking via `SetWinEventHook`) and hides automatically when a fullscreen app or game is active.
- **Widget Hub (`HubWindow`, `Ctrl+Alt+W`)**:
  - Rounded dark glass surface with live readings strip, search bar, and 2-row monochrome widget icon rail.
  - Includes 3 built-in widgets:
    1. **Now Playing**: Album art, track metadata, seek bar, playback controls, and master volume slider.
    2. **Notes & Tasks**: Autosaving plain-text `.txt` notes + SQLite-backed tasks with reminders, `+10 min` snooze, and Island due-task alerts.
    3. **Calculator**: Expression input + clickable keypad with operator chaining.
- **Pinned Widget Windows (`PinnedWidgetWindow`)**:
  - Pop out any widget into a borderless glass window that stays on the desktop layer by default, with an opt-in **Always-On-Top** pin toggle, collapse/expand, drag-to-move, corner resize, and monitor-edge snapping.
  - Remembers position, size, and state per monitor in `%LocalAppData%\IslandDesk\settings.json`.
- **Settings (`SettingsWindow`)**:
  - Island size (`Compact` / `Normal` / `Large`), screen position, Windows taskbar hide/show toggle (with out-of-process `IslandDesk.Watchdog` crash-safe restore), and fullscreen step-aside.
  - Dark Glass vs. OLED True-Black theme, accent color presets, and motion level (`Off` / `Calm` / `Normal` / `Lively`).
  - Start with Windows, screen-capture exclusion (`WDA_EXCLUDEFROMCAPTURE`), and JSON settings Export / Import / Reset.

## Global Hotkeys

| Shortcut | Action |
|---|---|
| `Ctrl+Alt+W` | Toggle Widget Hub |
| `Ctrl+Alt+H` | Toggle Island Pill visibility |

## Prerequisites

- Windows 10 (19041+) or Windows 11 (22621+ recommended)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

## Build & Run

```powershell
# Build IslandDesk.App (Release, x64)
dotnet build src/IslandDesk.App/IslandDesk.App.csproj -c Release -p:Platform=x64

# Generate merged WinUI 3 resources.pri for unpackaged launch
.\scripts\generate-pri.ps1 -OutDir .\src\IslandDesk.App\bin\x64\Release\net8.0-windows10.0.22621.0

# Run Unit Tests
dotnet test src/IslandDesk.Tests/IslandDesk.Tests.csproj -c Release

# Launch the app (or use the Tessera.lnk Desktop shortcut)
.\src\IslandDesk.App\bin\x64\Release\net8.0-windows10.0.22621.0\IslandDesk.App.exe
```

## Project Structure

- `scripts/generate-pri.ps1` — Generates merged `resources.pri` from `.pri`/`.xbf`/`.xaml`/asset outputs using `makepri.exe`.

- `src/IslandDesk.Core` — Domain models, interfaces, `EventBus`, `ReadingScheduler`, `WidgetRegistry` (zero UI/Windows dependencies).
- `src/IslandDesk.Platform.Windows` — Win32/WinRT interop (GSMTC media, CoreAudio volume, battery, global hotkeys, taskbar hide/show, fullscreen detection, startup registry).
- `src/IslandDesk.Theming` — Design tokens, `ThemeService`, and `GlassBackdropHelper` (`DesktopAcrylicController`).
- `src/IslandDesk.Storage` — Atomic JSON settings (`settings.json`), plain-text `.txt` notes, and SQLite task store (`islanddesk.db`).
- `src/IslandDesk.Widgets.NowPlaying` — Now Playing widget.
- `src/IslandDesk.Widgets.NotesTasks` — Notes & Tasks widget.
- `src/IslandDesk.Widgets.Calculator` — Calculator widget.
- `src/IslandDesk.Watchdog` — Out-of-process helper that restores the Windows taskbar if the main app exits abnormally.
- `src/IslandDesk.App` — WinUI 3 composition root and windows (`IslandWindow`, `HubWindow`, `PinnedWidgetWindow`, `SettingsWindow`).
- `src/IslandDesk.Tests` — xUnit unit tests for Core and Storage.
