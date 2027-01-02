# Changelog

All notable changes to **Tessera** (formerly IslandDesk) will be documented in this file.

## [0.3.1] - Full Aesthetics Redesign & Magic Swoosh Swarm
- **Glass System & Shell (`ui-tokens-shell`):** Upgraded to translucent plum-violet glass (`#B81F1A2E` / `#C8191526` / `#24FFFFFF` / `#38402A42`), calm aurora mauve-lavender accent (`#B89BE6` with dark `#14101C` ink `7.92:1` AAA), `24px` outer margins, `800×600` Hub with unboxed `TopReadingsStrip` + `WidgetHostPresenter` and duplicate Settings gear removed. Updated `AppSettings.cs` default accent to `#B89BE6`.
- **Media & Weather (`ui-media-weather`):** Removed duplicate `"Now playing"` eyebrow, added `88×88` hero art + spectral album-color gradient + 4-bar GPU equalizer + honest lyrics-ready card; fixed Weather forecast clipping with nested vertical/horizontal `ScrollViewer`s, `28px` hero temp, responsive `6px` range bars, and verified universal Segoe weather glyphs.
- **Productivity & System/Utility Widgets (`ui-productivity`, `ui-system-utility`):** Redesigned all 12 remaining widget XAMLs to strict `{11, 13, 16, 28}` type scale, `8pt` grid, `16px` specular glass cards, `ScrollViewer` overflow safety, tabular numerals, universal Segoe glyphs (zero tofu), `AutomationProperties.Name`, and zero hard-coded hex.
- **Magic Swoosh (`magic-swoosh`):** Added GPU 120Hz `AnimateMagicSwooshIn` / `AnimateMagicSwooshOut` so pinned widgets fly smoothly out of and back into the Dynamic Island pill (interruptible mid-flight, instant on reduced motion, releases views & trims working set on unpin).

## [0.3.0] - Swarm Feature Wave (14 Widgets, Alt+Space Launcher, 18 Looks, Pin P0 Fix)
- **Pin Crash P0 (`pin-hardening`):** Root-caused cached widget views (`Calculator`, `Calendar`, `System`, `Timer`) already parented in `HubWindow.WidgetHostPresenter`; added safe view cloning/detach guards, `PinnedCardGeometry` pure math + 9 xUnit tests, `60%–200%` scale controls (`-`/`+` & `Ctrl+Wheel`), and persisted `ScaleFactor`/`IsTucked`/`TuckSide`.
- **Coexistence (`coexistence`):** Added generic `HotkeyService.Register(...)` (`Alt+Space`), opt-in `LockKeyWatcher` (Caps/Num/Scroll Lock), safe `BluetoothWatcher`, and `ToastNotificationService` Quiet/Streamer Mode flags + durations (Volume `2.5s`, BT `3.5s`, Lock `1.8s`, Task `10m`).
- **7 New Original Widgets (14 Total, Zero Hard-Coded Hex):** `QuickLaunch`, `Shelf`, `Clipboard`, `Network`, `HealthCheck`, `Notifications`, and `Companion` (18×14 semantic pixel-art cat inspired by `pixelcore`).
- **Alt+Space Universal Launcher (`dock-launcher`):** Added `LauncherWindow` with instant widget/tool search, inline safe arithmetic evaluator, `Up`/`Down`/`Enter`/`Escape` navigation, and `OutsideClickWatcher` dismissal.
- **18 Original Looks (`looks-engine`):** Added `LookPreset` + `LookCatalog` (18 original looks, WCAG contrast-verified via 6 xUnit tests in `LookCatalogTests`).
- **Verification:** 10/10 projects built cleanly (**0 warnings, 0 errors**), `IslandDesk.Tests` **20/20 passed**, all 14 widget `.xbf`s packaged into `resources.pri`.

## [0.2.3] - Borderless Frame Fix, AuroraSilk Glass UI & P1 Features
- **White DWM Border Fix (All Windows):** Added `WindowHelper.StripWin32Frame(_hwnd)` (`WS_POPUP`, zero `DwmExtendFrameIntoClientArea`, `DWMWCP_DONOTROUND`, `DWMWA_BORDER_COLOR`/`DWMWA_CAPTION_COLOR = NONE`, `SWP_FRAMECHANGED`) and `ApplyPillRegionFromWindowRect(_hwnd, 20)` on `HubWindow`, `SettingsWindow`, `WallpaperWindow`, and `DesktopCanvasWindow`. Verified 400% corner crops at 125% DPI (`hub_verify/corner_*_400.png`).
- **AuroraSilk Glass UI Redesign:** Replaced flat `SolidGray` default with layered liquid-silk aurora vector wallpaper (`WallpaperWindow.xaml`), added `IslandTextTertiaryBrush` + translucent plum-charcoal tokens + `#59FFFFFF → #1FFFFFFF` specular rims (`ThemeService.cs`, `App.xaml`), and updated `DesktopCanvasWindow.xaml`, `HubWindow.xaml`, and all 7 widget XAMLs to the 8pt grid and 4-size type scale with zero hard-coded hex colors.
- **P1 Features:** Added `OutsideClickWatcher` (`WH_MOUSE_LL`) + `Esc` dismiss (**P1-1**), `IThemeService` reduced-motion + conditional `_pixelShiftTimer` in `WallpaperWindow` (**P1-4**), `ToastNotificationService` transient volume (`2.5s`) and due-task (`10 min`) toasts (**P1-5**), and pinned-widget edge snap, double-click fold, left/right edge tuck (`6 DIP` hover restore), and persisted AoT toggle (**P1-6**).
- **Build Reliability:** Unstaged all 1,315 tracked `bin/`/`obj/` files from the git index (`TRACKED_BUILD_FILES_LEFT=0`), eliminating transient `user-mapped section open` build locks.

## [0.2.2] - P0 Behavior & Stability Fixes
- **G-P0-1 (`NowPlayingView`):** Removed XAML initial `Value="0"`/`"50"` and added initialization null guards in `ValueChanged` handlers, fixing the `XamlParseException` (`RangeBase.Value`).
- **G-P0-2 (Fullscreen Step-Aside):** Wired `FullscreenStateChangedEvent` into `DesktopCanvasWindow` to hide Island/pinned cards/equalizer during fullscreen when `StepAsideOnFullscreen` is enabled, restoring with a `350 ms` debounce on exit.
- **G-P0-3 (`WS_EX_NOACTIVATE`):** Set `noActivate: true` on `DesktopCanvasWindow` (`ex=0x08000180`).
- **G-P0-4 (System Events):** Added zero-polling `SystemMessageWatcher` (`WM_DISPLAYCHANGE`, `WM_DPICHANGED`, `WM_POWERBROADCAST`, `WM_WTSSESSION_CHANGE`, `TaskbarCreated`) to re-clamp windows, pause/resume timers on sleep/lock, and re-hide the taskbar after Explorer restarts.
- **G-P0-5 (Z-Order Inversion):** Ensured `WallpaperWindow.SyncZOrder` always places Wallpaper strictly below `DesktopCanvas` (`Z=26` Canvas above `Z=27` Wallpaper verified live).
- **Theme & Idle Timer:** Added `ThemeCombo` (`Dark Glass`, `OLED Black`, `Light Glass`) with `ElementTheme` sync, stopped `TimerView`'s 33ms timer when idle, styled `QuickVolumeSlider` with `IslandAccentBrush`, and fixed `QuickCard` hit-test height measure.

## [0.2.1] - Audit, Efficiency & Design Token Alignment
- **REA Analysis & Audit (`AUDIT.md`):** Static REA inspection of `Ember.exe` (`2.5.166`, SHA-256 `8b08744aa4921889ebefd534229739bc80a80cb7c6fb18310535acab75c05457`) covering Efficiency Mode, `<gcConcurrent enabled="false"/>`, `UpdateLayeredWindow`/DComp, GSMTC, `SHQueryUserNotificationState`, and `GetDpiForMonitor`. Zero Ember code/assets copied.
- **Performance & Memory:** Added `ProcessOptimizer` (Windows Efficiency Mode / EcoQoS, `BelowNormal` priority, `EmptyWorkingSet` trimming on idle & Hub hide) and `<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>` + `<ServerGarbageCollection>false</ServerGarbageCollection>` + `<TieredPGO>true</TieredPGO>`.
- **Plugin & Timer Architecture:** Replaced `NotesTasksWidget`'s standalone 15s `Timer` with coalesced `TaskDueReadingProvider`; guarded `MediaReadingProvider` against redundant paused broadcasts; added bounded `LruCache<TKey, TValue>` (capacity 8) for `NowPlayingView` artwork + unit test in `IslandDesk.Tests`.
- **Design Tokens & Accessibility:** Added semantic theme tokens (`IslandPillSurfaceBrush`, `IslandSpecularBorderBrush`, `IslandSubtleBrush`, `IslandTrackBrush`, `IslandOnAccentBrush`), **Light Glass** theme tokens, Windows reduced-motion (`UISettings.AnimationsEnabled`), `AutomationProperties.Name` on icon-only controls, and removed hard-coded hex colors from `DesktopCanvasWindow`, `HubWindow`, `NowPlayingView`, `CalculatorView`, `CalendarView`, `SystemView`, and `TimerView`.
- **Packaging & Fixes:** Nested all 7 widget `.xbf` files inside `resources.pri`, eliminated white DWM borders (`ApplyDwmNoRoundCorners` + exact `SetWindowRgn`), fixed `QuickCard` animation (`Translation` vs `Offset`), fixed `Shell_NotifyIcon` (`shell32.dll`), wired complete tray shutdown, added `.gitignore`, and auto-relinked `Tessera.lnk` on build.

## [0.1.0] - Phase 1 (Initial Release)

### Added
- **Tessera Branding & Launcher**: Branded user-facing documentation, `Tessera.lnk` Desktop shortcut, and `scripts/generate-pri.ps1` WinUI 3 `resources.pri` packaging step.
- **IslandDesk.Core**: `IWidget`, `IWidgetRegistry`, `IIslandReadingProvider`, `IReadingScheduler`, `IEventBus` with typed events, `AppSettings` schema v1, and `IThemeService`.
- **IslandDesk.Platform.Windows**: Win32/WinRT services for GSMTC media sessions, CoreAudio master volume, battery status, global hotkeys (`Ctrl+Alt+W`, `Ctrl+Alt+H`), multi-monitor taskbar hide/show, instant `SetWinEventHook` foreground/desktop Z-order tracking, fullscreen detection, per-monitor bounds/DPI enumeration, and Start with Windows registry integration.
- **IslandDesk.Watchdog**: Out-of-process helper that monitors `IslandDesk.App` PID and restores the Windows taskbar on abnormal exit.
- **IslandDesk.Storage**: Atomic JSON settings service with schema migration and export/import, plain-text `.txt` notes repository, and SQLite task store.
- **IslandDesk.Theming**: Dark Glass and OLED True-Black design tokens, live accent/motion switching, and `GlassBackdropHelper` (`DesktopAcrylicController`).
- **Widgets**:
  - `IslandDesk.Widgets.NowPlaying`: Cover art, track metadata, seek bar, playback controls, and volume slider.
  - `IslandDesk.Widgets.NotesTasks`: Autosaving plain-text notes + SQLite tasks with reminders and `+10 min` snooze.
  - `IslandDesk.Widgets.Calculator`: Expression input, clickable keypad, history, and operator chaining.
- **IslandDesk.App**: WinUI 3 composition root, `IslandWindow` pill with inline expandable quick card and animated equalizer bars, `HubWindow`, `PinnedWidgetWindow` (desktop-only default Z-order with opt-in Always-On-Top pin, drag, resize, edge snap, per-monitor persistence), and `SettingsWindow`.
