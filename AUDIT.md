# Tessera (IslandDesk) — REA, Architecture, UI & Performance Audit

> **Date:** 2 Jan 2027
> **Policy:** Original assets, names, tokens, and code only. Zero Ember code/branding/assets copied.
> **Reference binary analyzed (static only):** `C:\Users\21meh\AppData\Local\Programs\Ember\Ember.exe` (`2.5.166.0`, `10,462,720` bytes, SHA-256 `8b08744aa4921889ebefd534229739bc80a80cb7c6fb18310535acab75c05457`)

---

## 1. REA Evidence Summary (Ember 2.5.166)

### Observed Facts (with Evidence IDs)
- **Runtime & Packaging (`ev_cbfd6c1a...`, `ev_6c65b6d6...`):**
  - PE32+ x86_64 IL-only managed assembly (`.NET Framework 4.0.30319`), 2,311 TypeDefs, 17,453 MethodDefs, 818 P/Invoke ImplMaps, 19 AssemblyRefs, 2 embedded manifest resources (`ember-parts.bin` 121 KB, `towns.gz` 2.06 MB offline city index).
  - `Ember.exe.config` sets `<gcConcurrent enabled="false"/>` (non-concurrent workstation GC for minimal background thread/memory overhead).
  - UI framework (`ev_1baf0325...`): `System.Windows.Forms` + `System.Drawing` + WinRT projections (`Windows.Media`, `Windows.Devices`, `Windows.UI`, `Windows.Graphics`, `Windows.Services`, `UIAutomationClient`) — zero Electron/WPF/WinUI overhead.
- **Subsystem Mechanisms (static API/type scan + local logs):**
  - **Efficiency & Idle Budget (`ember.log`, PE `#Strings`):** Enables Windows Efficiency Mode via `SetProcessInformation` (`PowerThrottling`), runs `BelowNormal` priority (elevating only the drawing thread), and calls `EmptyWorkingSet`.
  - **Island Glass & Shape:** Uses `UpdateLayeredWindow` / `CreateDIBSection` (32-bit premultiplied ARGB per-pixel alpha) and `DCompositionCreateDevice` (`CompositionBackdropBrush`, `CompositionRoundedRectangleGeometry`, `CompositionGeometricClip`, specular rim/bevel parameters).
  - **Taskbar & Watchdog:** `SHAppBarMessage` + `FindWindow` (`Shell_TrayWnd` / `Shell_SecondaryTrayWnd`) + `Watchdog` restore path + `ProcessWait`.
  - **Media Session:** Windows GSMTC (`GlobalSystemMediaTransportControlsSessionManager`, `MediaProperties`, `PlaybackInfo`, `TimelineProperties`, `PlaybackControls`).
  - **Hub / Outside-Click Dismiss (`hub.log`):** Low-level mouse hook (`SetWindowsHookEx`) dismisses the Hub on any press outside bounds.
  - **Fullscreen Step-Aside:** `SHQueryUserNotificationState` + `EnumDisplayMonitors` + `DwmGetWindowAttribute`.
  - **DPI Handling:** `SetProcessDpiAwarenessContext` + `GetDpiForMonitor` per monitor.

### Limitations & Unknowns
- Static REA inspection did not execute `Ember.exe` or decompile full CIL bodies past the 64 MB `max_metadata_representation_bytes` cap (`ev_2aa8c00b...`).
- `IMAGE_DIRECTORY_ENTRY_IMPORT` is absent (`ev_8a9f6395...`) because this is an IL-only managed PE; Win32 imports live in CLI `ImplMap` metadata.
- `ember.log` shows `trace start failed: error 5` (Access Denied) confirming ETW PresentMon requires elevated / `Performance Log Users` permission.
- `winapp` CLI is **not** installed on this host, so automated UI tests/perf traces use `dotnet build`/`dotnet test` and PowerShell `CopyFromScreen` captures rather than `winapp ui` / `winapp perf`.

---

## 2. Current App Audit (Ranked P0 / P1 / P2)

### Latest Verified Measurements (Host: Win11 24H2, 120 DPI)
| Metric | Before Fixes | v0.2.2 (Idle) | v0.2.3 (AuroraSilk) | Target |
|---|---|---|---|---|
| **WorkingSet64** | `195.93 MB` | **`33.92 MB`** (-83%) | `57.31 MB` | `<50 MB` idle |
| **PrivateMemorySize64** | `122.35 MB` | `111.10 MB` | `129.21 MB` | WinUI 3 floor (vs Ember WinForms `62.96 MB`) |
| **Idle CPU (3s sample)** | `0.39%` | **`0.04%`** (-90%) | **`0.33%`** | `<1%` idle (met) |
| **Threads** | `79` | `80` | `80` | — |
| **Priority Class** | `Normal` | **`BelowNormal`** (+ EcoQoS) | **`BelowNormal`** (+ EcoQoS) | `BelowNormal` |
| **Focus Steal** | — | **`False`** | Explorer transition on `.lnk` | Must not steal focus |
| **Crash Log** | `NO_CRASH_LOG` | **`NEW_CRASH_BYTES=0`** | **`NEW_CRASH_BYTES=0`** | Clean |
| **Unit Tests** | `4/4` | **`5/5`** | **`5/5`** | All passing |

### P0 — Critical Bugs, Architecture Gaps & Performance Budget
| ID | Issue | Location | Fix |
|---|---|---|---|
| **P0-1** | No Efficiency Mode, `BelowNormal` priority, `EmptyWorkingSet`, or `<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>` → `122.35 MB` private / `195.93 MB` WS. | `IslandDesk.App.csproj`, `App.xaml.cs` | Add `ProcessOptimizer` + GC config flags; trim working set after launch & window close. |
| **P0-2** | `NotesTasksWidget` uses a standalone `new Timer(15s)` bypassing `IReadingScheduler`. | `NotesTasksWidget.cs:50` | Replace with `TaskDueReadingProvider` registered in `IReadingScheduler` (coalesced single loop). |
| **P0-3** | `ThemeService` ignores Windows reduced-motion (`UISettings.AnimationsEnabled`) and lacks a Light theme mode. | `ThemeService.cs`, `App.xaml` | Read `UISettings.AnimationsEnabled`, add `Light Glass` theme tokens + `SettingsWindow` toggle. |
| **P0-4** | `MediaReadingProvider` emits `MediaChangedEvent` on every poll even when metadata/playback are unchanged and paused. | `MediaReadingProvider.cs` | Guard event publish: emit only on metadata/play-state change, or position change while playing. |
| **P0-5** | `NowPlayingView` caches only a single artwork bitmap instead of a bounded LRU cache. | `NowPlayingView.xaml.cs` | Add thread-safe `LruCache<TKey, TValue>` in `IslandDesk.Core` (`capacity: 8`). |

### P1 — UI Pixel-Match vs Reference Screenshots & Design Token Purity
| ID | Issue | Location | Fix |
|---|---|---|---|
| **P1-1** | Hard-coded `#RRGGBB` / `FromArgb` literals scattered across `DesktopCanvasWindow`, `HubWindow`, `NowPlayingView`, `CalculatorView`, `CalendarView`, `SystemView`, `TimerView`, `NotesTasksView`. | 11 XAML/C# files | Centralize semantic brushes (`IslandPillSurfaceBrush`, `IslandWarmCardBrush`, `IslandActiveRailBrush`, `IslandSubtleBrush`, `IslandTrackBrush`, `IslandOnAccentBrush`, `IslandSpecularBorderBrush`) in `ThemeService` + `App.xaml`. |
| **P1-2** | Island pill lacks 1px top inner specular highlight and uses default blue Windows slider inside Quick Card. | `DesktopCanvasWindow.xaml` | Add top-down `LinearGradientBrush` specular border, `14px` reading spacing, and accent-styled slider. |
| **P1-3** | `HubWindow` top readings chips are slightly boxed vs `02-hub-system.webp` muted minimal strip. | `HubWindow.xaml(.cs)` | Clean muted strip, `780px` width, `22px` outer radius, consistent icon rail + header spacing. |
| **P1-4** | Icon-only buttons missing `AutomationProperties.Name` for accessibility/UIA. | `DesktopCanvasWindow.xaml`, `HubWindow.xaml` | Add explicit `AutomationProperties.Name` attributes. |

### P2 — Cleanup & Remaining Roadmap
| ID | Issue | Status / Notes |
|---|---|---|
| **P2-1** | Legacy `IslandWindow.xaml` & `PinnedWidgetWindow.xaml` still present alongside `DesktopCanvasWindow`. | Kept untouched for now; `DesktopCanvasWindow` is the active shell. |
| **P2-2** | Windows 11 24H2 (`26100`) `SetParent(workerW)` crashes `CoreMessagingXP.dll` (`0xc000027b`). | Resolved via `WS_EX_LAYERED \| WS_EX_TRANSPARENT` + `GWLP_HWNDPARENT=Progman`. |
| **P2-3** | `winapp` CLI not installed on this machine. | Verification uses `dotnet build` (`TreatWarningsAsErrors`), `dotnet test`, and DPI-aware PowerShell captures. |
| **P2-4** | `bin/` & `obj/` previously tracked in git (1,315 files), causing `user-mapped section open` build locks. | **Resolved** (`TRACKED_BUILD_FILES_LEFT=0`). |
| **P2-5** | White DWM 1px border on `HubWindow`, `SettingsWindow`, `WallpaperWindow`, and `DesktopCanvasWindow`. | **Resolved** via `WindowHelper.StripWin32Frame(_hwnd)` + `ApplyPillRegionFromWindowRect`. |
| **P2-6** | **Still To Build (GOD Version Roadmap):** 14 remaining widgets, floating dock/top bar, `Alt+Space` launcher, 18 one-click looks, `spectral.js` wallpaper palette mixing, video wallpapers, companion cat, custom sign-in. | Scheduled after P1 manual verification pass. |
