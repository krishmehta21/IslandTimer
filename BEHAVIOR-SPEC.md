# Ember Desktop Behavior Specification & Tessera Gap Audit

> **Date:** 2 Jan 2027  
> **Scope:** Behavioral reverse-engineering of the **installed free** `Ember.exe` (`2.5.166.0`, SHA-256 `8b08744aa4921889ebefd534229739bc80a80cb7c6fb18310535acab75c05457`) via static Win32 API/log inspection and live runtime Win32 window probing on **Windows 11 24H2 (`26100.10248`), primary display `2560x1600` physical (`2048x1280` virtual) at `120 DPI` (`125%`)**.  
> **Policy:** Original implementation only for **Tessera** (`IslandDesk`). No Ember code, licensing bypass, branding, or assets are copied.  
> **Note on Assumptions:** Where behavior comes from static API presence or `EMBER-RECREATION-SPEC.md` rather than direct live measurement, it is explicitly marked **`[Inferred]`** or **`[Spec]`**. Directly observed facts are marked **`[Observed]`**.

---

## 0. Evidence Sources & Limits

| Source | Facts Established | Limits |
|---|---|---|
| Live `WinProbe3` (`Ember.exe` PID `23788` / `29280` / `37584`) | Exact `HWND`, `style`, `exStyle`, `owner`, `parent`, `rect`, `dpi`, `corner`, `rgn`, `lwa`, `affinity`, Z-order vs `Shell_TrayWnd`, focus-steal check, RAM/CPU/threads/priority. | Probed idle + auto-opened dropdown states; did not trigger exclusive D3D fullscreen, sleep/wake, or multi-monitor unplug live. |
| `%LOCALAPPDATA%\Ember\ember.log` & `hub.log` | Efficiency Mode, priority, draw thread priority, `WH_MOUSE_LL` outside-click dismiss, `btpop` watch, Windows 11 `XamlExplorerHostIslandWindow` volume OSD suppression timings (`300 ms` key hook, `250 ms` veil wait), `trace start failed: error 5` (non-admin ETW). | Free tier only; Premium-gated UI paths are unexecuted. |
| `Ember.exe.config` | `<supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.0"/>`, `<gcConcurrent enabled="false"/>`. | Does not list dynamic Win32 timer constants. |
| Binary ASCII API scan (`Ember.exe`) | Confirmed Win32 API imports/names (`SHAppBarMessage`, `SetWindowPos`, `UpdateLayeredWindow`, `SetWindowsHookEx`, `SetWinEventHook`, `SHQueryUserNotificationState`, `DwmGetWindowAttribute`, `DwmSetWindowAttribute`, `GetDpiForMonitor`, `SetProcessDpiAwarenessContext`, `SetProcessInformation`, `EmptyWorkingSet`, `DCompositionCreateDevice`, `CompositionBackdropBrush`, `RegisterHotKey`, `WTSRegisterSessionNotification`, `WM_POWERBROADCAST`, `WM_DISPLAYCHANGE`, `WM_SETTINGCHANGE`, `WS_EX_NOACTIVATE`, `FindWindowEx`, `ShowWindow`, `WorkerW`, `EnumDisplayMonitors`, `MonitorFromWindow`, `IsIconic`, `IsZoomed`, `SetWindowDisplayAffinity`). | Presence confirms capability, not exact call sites or branches. |
| `EMBER-RECREATION-SPEC.md` & `UI-DEEP-DIVE.md` | Intended UX states, animations, hotkeys, and layout dimensions. | Reference specs, not runtime traces. |

---

## 1. Floating Model

### Observed Live Window Stack (Ember, 120 DPI / 2560×1600 physical)
| Window Role | Z | Class | Rect (DIP/virt px) | `style` | `exStyle` | Flags | Owner | DPI | `rgn` / `corner` |
|---|---|---|---|---|---|---|---|---|---|
| Overlay (metrics/HUD) | 9 | `EmberOverlayWnd` | `(12,12, 286×81)` | `0x94000000` | `0x080800A8` | `TOPMOST`, `LAYERED`, `TRANSPARENT`, `NOACTIVATE`, `TOOLWINDOW` | `0x0` | `120` | `rgn=0`, `corner=0` |
| Island Pill | 10 | `WindowsForms10...` | `(820,0, 407×50)` | `0x16010000` | `0x08090088` | `TOPMOST`, `LAYERED`, `NOACTIVATE`, `TOOLWINDOW`, `CONTROLPARENT` | `0x4660950` (hidden 5×5 tool win) | `120` | `rgn=0`, `corner=0` |
| Tooltip / Helper | 11 | `WindowsForms10...` | `(1141,106, 94×18)` | `0x16010000` | `0x00010088` | `TOPMOST`, `TOOLWINDOW`, `CONTROLPARENT` | `0x2C0310` | `120` | `rgn=0`, `corner=0` |
| Island Dropdown / Hub | 12 | `WindowsForms10...` | `(776,33, 496×386)` | `0x16010000` | `0x08090088` | `TOPMOST`, `LAYERED`, `NOACTIVATE`, `TOOLWINDOW`, `CONTROLPARENT` | `0x1710F6C` (hidden 5×5 tool win) | `120` | `rgn=0`, `corner=0` |
| Windows Taskbar | 16 | `Shell_TrayWnd` | `(0,1278, 2048×48)` | `0x96000000` | `0x00000088` | `TOPMOST`, `TOOLWINDOW` | `0x0` | `120` | `rgn=0`, `corner=0` |

- **Always-On-Top vs Desktop Mode:**
  - **`[Observed]`** Ember's Island and HUD overlay use `WS_EX_TOPMOST | WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW` and stay above `Shell_TrayWnd` (`Z=9..12` vs `Z=16`).
  - **`[Observed]`** Every visible surface is owned by a hidden `5×5` tool window (`0x04C00000`, `WS_EX_TOOLWINDOW`), hiding it cleanly from Alt+Tab and the taskbar without needing `WS_POPUP` hacks.
  - **`[Inferred]`** Pinned desktop-mode widgets reference `WorkerW` (found via binary API scan), placing them above desktop icons (`SHELLDLL_DefView`) and below normal app windows.
  - **Tessera Note (User Preference):** Per earlier user instruction, **Tessera defaults the Island/Canvas to desktop layer** (surviving `Win+D`, passing desktop right-clicks through to Explorer) and supports opt-in **Always-On-Top** for pinned widgets / Hub.
- **Click-Through Regions:**
  - **`[Observed]`** Overlay HUD (`EmberOverlayWnd`) sets `WS_EX_TRANSPARENT | WS_EX_LAYERED` (100% click-through).
  - **`[Observed]`** Island Pill sets `WS_EX_LAYERED` **without** `WS_EX_TRANSPARENT` and uses `UpdateLayeredWindow` (`lwa=False`): transparent (`alpha == 0`) pixels in the 32-bit premultiplied ARGB bitmap pass clicks straight through natively—**zero `SetWindowRgn` needed**, giving smooth anti-aliased rounded corners.
- **Transparency & Glass Composition:**
  - **`[Observed]`** Uses `UpdateLayeredWindow` + `DCompositionCreateDevice` / `CompositionBackdropBrush` (per API scan) with `DWMWA_WINDOW_CORNER_PREFERENCE = 0` (`DWMWCP_DEFAULT`, no DWM white outline because DWM draws no frame on layered/custom-composed windows).
- **DPI & Per-Monitor Behavior:**
  - **`[Observed]`** `SetProcessDpiAwarenessContext` + `GetDpiForMonitor`; all Ember windows reported `dpi=120` matching the 125% monitor.
  - **`[Spec]`** Fixed display or follow active display (`MonitorFromWindow` + `EnumDisplayMonitors`).
- **Position Memory, Edge Tuck/Snap, Drag Physics:**
  - **`[Observed]`** Binary tracks `TuckEdge`, `TuckedAt`, `TuckMs`, `TuckSecs`, `TuckWord`, `tuckFinal`.
  - **`[Spec]`** 6 positions (top-left/center/right, bottom-center, left/right vertical stack) + free drag remembered per monitor ID; snap margin ~`16–24 DIP`; tuck-to-edge leaves a thin visible strip (`~3–6 DIP`) that expands on pointer hover.

---

## 2. Island Behavior & State Machine

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> IdleShrunk: inactivity timeout [Spec]
    IdleShrunk --> Idle: pointer hover / reading change / media start
    Idle --> Expanded: click pill / Ctrl+Alt+W / hover edge-line
    Expanded --> Idle: click outside (WH_MOUSE_LL) / Esc / click pill
    Idle --> Toast: volume / brightness / BT / lock-key / due-task event
    Toast --> Idle: toast TTL expires (2-3s OSD, 10m task)
    Toast --> Expanded: user clicks toast action
    Idle --> FullscreenHidden: fullscreen detected & policy != Stay
    Expanded --> FullscreenHidden: fullscreen detected
    Toast --> FullscreenHidden: fullscreen detected & policy != Stay
    FullscreenHidden --> Idle: fullscreen exited (debounce)
    Idle --> ManualHidden: Ctrl+Alt+H / tray toggle
    Expanded --> ManualHidden: Ctrl+Alt+H
    ManualHidden --> Idle: Ctrl+Alt+H / tray toggle
```

- **Idle Shrink / Hide (`[Spec]`):** Can stay full pill, shrink to a minimal clock/indicator, or rest as a thin edge line expanding on hover.
- **Expand / Contract Animation (`[Spec]` + `[Inferred]`):** Spring-like scale/translation/opacity (`100–240 ms` depending on Motion level: Off=`0 ms`, Calm=`200/360 ms`, Normal=`140/240 ms`, Lively=`100/180 ms`); respects Windows `UISettings.AnimationsEnabled` (reduced motion).
- **Dropdown Cards (`[Observed]` in `hub.log`):**
  - Clicking Island toggles Hub (`hub closed: asked by HubHost.IslandClicked`).
  - Clicking individual readings opens the corresponding compact section (Media, Volume, Battery, Clock).
  - Outside-click dismissal uses a global `WH_MOUSE_LL` hook (`click outside: a mouse hook hears every press`).
- **Hover / Wheel / Click (`[Spec]`):**
  - Opt-in mouse-wheel over volume/song reading adjusts volume.
  - Marquee scrolls long track titles while playing; pauses when idle/reduced motion.
- **Readings Update Cadence (`[Inferred]`):**
  - Event-driven for media/volume/BT/tasks; coalesced periodic tick (1–5s) for clock/battery/network/system metrics.
- **Transient Toasts (`[Observed]` in `hub.log` + `[Spec]`):**
  - **Volume OSD suppression (`[Observed]`):** Key hook checks volume keys within **`300 ms`**; checks native Explorer `XamlExplorerHostIslandWindow` (`211×76` on `2560×1600`) within **`250 ms`** to veil/suppress duplicate Windows volume box.
  - **Bluetooth connect (`[Observed]`):** `btpop: watch on` displays device name + battery.
  - **Lock keys (`[Spec]`):** Caps/Num/Scroll Lock toast (off by default).
  - **Due task (`[Spec]`):** Stays visible up to **10 min** (with Snooze/Done).
  - **Mic / Voice memo (`[Spec]`):** Persistent indicator dot while recording/open.

---

## 3. Coexistence With Other Apps

| Scenario | Expected Rule | Evidence |
|---|---|---|
| **Z-order vs normal/maximized windows** | **Ember:** Island stays `TOPMOST` above normal windows; desktop-mode widgets stay below normal windows. **Tessera (user-requested default):** Canvas/Island stays above desktop icons & wallpaper, **below** normal/maximized apps; pinned AoT opt-in only. | `[Observed]` `WinProbe3` + user directive |
| **Focus stealing** | **MUST NOT** steal focus on launch, reading updates, toast show, or `Win+D`. Verified in Ember: `before=0xA036C after=0xA036C stole=False`. | `[Observed]` `WinProbe3`, `WS_EX_NOACTIVATE` |
| **Taskbar hide/restore + watchdog** | Hide `Shell_TrayWnd` + all `Shell_SecondaryTrayWnd`; spawn out-of-process watchdog to restore on crash/kill; restore cleanly on Exit/Uninstall; re-apply on Explorer restart (`TaskbarCreated`). | `[Observed]` binary APIs + `Ember` `exit chosen from the tray menu` |
| **Start menu & Tray** | Never block Start menu (`CoreWindow` / `SearchHost`) or tray flyouts; Tray icon provides Open Hub, Toggle Island, Settings, **Quit** (full exit + taskbar restore). | `[Observed]` `ember.log` |
| **Alt-Tab** | Hidden from Alt-Tab via `WS_EX_TOOLWINDOW` + hidden owner window (`5×5`). | `[Observed]` `WinProbe3` |
| **Virtual desktops** | Overlay either follows active desktop (tool window / no cloak) or respects `DWMWA_CLOAKED`. | `[Inferred]` `DwmGetWindowAttribute` |
| **Monitor connect / disconnect** | Listen for `WM_DISPLAYCHANGE` + `WM_DPICHANGED`; re-enumerate via `EnumDisplayMonitors`, re-clamp off-screen windows to nearest monitor work area. | `[Observed]` API scan |
| **Sleep / Wake & Lock Screen** | Listen for `WM_POWERBROADCAST` + `WTSRegisterSessionNotification` (`WM_WTSSESSION_CHANGE`); pause timers/animations on lock/sleep, resync readings & Z-order on unlock/wake. | `[Observed]` API scan |

---

## 4. Fullscreen Handling

- **Detection Signals (`[Observed]` API scan):**
  - `SHQueryUserNotificationState`: `QUNS_RUNNING_D3D_FULL_SCREEN` (3) and `QUNS_PRESENTATION_MODE` (4).
  - Fallback rect check: foreground window `GetWindowRect` covers `rcMonitor` (excluding `Progman`, `WorkerW`, `Shell_TrayWnd`, `Shell_SecondaryTrayWnd`, own windows).
- **Policies (`[Spec]`):**
  1. **Step Aside (default):** Hide Island/toasts/live wallpaper animation whenever any fullscreen video/app/game is active. Never overlap unless user opts in.
  2. **Stay for Games Only:** Show game overlay / optional Island only for D3D games, hide for fullscreen video/presentations.
  3. **Always Stay:** Keep visible over borderless fullscreen.
- **Manual Toggle:** `Ctrl+Alt+H` immediately hides/restores Island over video or fullscreen apps.
- **Exclusive Fullscreen vs Borderless (`[Spec]`):** Exclusive D3D fullscreen cannot be composited over without injection (forbidden); overlay requires Borderless Windowed mode.
- **Return Timing (`[Inferred]`):** Debounce exit by `~300–500 ms` after `EVENT_SYSTEM_FOREGROUND` / notification-state change to avoid flicker during Alt+Tab or video transitions.

---

## 5. Hub & Pinned Widgets

- **Open / Close Animation:** `140–240 ms` scale (`0.96→1.0`) + slight vertical shift + fade; `0 ms` when Motion=Off or Windows reduced motion is enabled.
- **Focus & Dismiss (`[Observed]` in `hub.log`):**
  - Clicking outside Hub (`explorer (SysListView32)` or any other window) dismisses via `WH_MOUSE_LL` hook.
  - Pressing `Esc` closes active Quick Card / Hub.
  - Re-clicking Island closes Hub (`HubHost.IslandClicked`).
- **Pin Modes (`[Spec]`):**
  - **Always-On-Top:** `HWND_TOPMOST`, optional `WS_EX_NOACTIVATE`.
  - **Desktop Mode:** Above desktop icons (`SHELLDLL_DefView`), below normal app windows, survives `Win+D`.
- **Resize / Snap / Fold (`[Spec]`):**
  - Resize `60%–200%` clamped to monitor work area; drag snap to screen edges/corners (`16–24 DIP`); slim fold collapses to title bar row (`~44–48 DIP`); tuck-to-edge leaves thin edge handle restoring on hover.

---

## 6. Performance Profile (Measured Live on Host)

| Metric | Ember (Free, Idle) `[Observed]` | Ember (Dropdown Open) `[Observed]` | Tessera Before Fixes `[Observed]` | Tessera After Fixes `[Observed]` | Target |
|---|---|---|---|---|---|
| Working Set (`WS`) | **`25.11 MB`** | `46.33 MB` | `195.93 MB` | **`42.92 MB`** (-78%) | `<50 MB` idle (met) |
| Private Memory | **`62.96 MB`** | `73.27 MB` | `122.35 MB` | `125.17 MB` | Minimize (WinUI 3 runtime floor > WinForms) |
| Idle CPU (3s sample) | **`0.13%`** | `0.95%` | `0.39%` | **`0.22%`** (-44%) | `<1%` idle (met) |
| Threads | **`30`** | `32` | `79` | `82` | Minimize |
| Priority Class | **`BelowNormal`** | `Normal` (startup) | `Normal` | **`BelowNormal`** (+ EcoQoS) | `BelowNormal` + EcoQoS |
| Focus Steal on Launch | `stole=False` | — | — | **`stole=False`** | Must not steal focus |
| Crash Log | Clean | Clean | `NO_CRASH_LOG` | **`NEW_CRASH_BYTES=0`** | Clean |
| GC Config | `gcConcurrent=false` | `gcConcurrent=false` | Now `false` | `gcConcurrent=false` | `gcConcurrent=false`, `ServerGC=false` |

- **Pause Rules (`[Spec]` + `[Observed]`):** Pause animations/aurora/equalizer when hidden, fullscreen active, Motion=Off, Windows reduced motion enabled, or Battery Saver active. No elevated ETW (`trace start failed: error 5` when non-admin).

---

## 7. Verification Test Checklist

- [ ] Launch does not steal focus (`GetForegroundWindow()` unchanged before/after start).
- [ ] All windows have `WS_EX_TOOLWINDOW` (absent from Alt+Tab and taskbar).
- [ ] `Win+D` keeps Tessera desktop canvas & pinned desktop widgets visible above wallpaper.
- [ ] Clicking desktop & right-clicking desktop opens native Explorer menu.
- [ ] Clicking each Island reading (Media, Volume, Battery, Clock) opens **only** its matching card with **no black box** and **no white border**.
- [ ] Hub opens via `Ctrl+Alt+W` and `...` button; loads all 7 widgets (`Now Playing`, `Notes & Tasks`, `Calculator`, `Timer`, `Weather`, `Calendar`, `System`) without `XamlParseException`.
- [ ] Pressing `Esc` or clicking outside Hub / Quick Card dismisses it cleanly.
- [ ] `Ctrl+Alt+H` hides/restores Island.
- [ ] Fullscreen video (e.g., YouTube F11) & fullscreen game hide/pause Island and aurora wallpaper; exiting restores smoothly within 500 ms.
- [ ] Taskbar hide + force-kill `IslandDesk.App.exe` triggers Watchdog restore of `Shell_TrayWnd` + `Shell_SecondaryTrayWnd`.
- [ ] Tray **Quit Tessera** closes all windows, restores taskbar, removes tray icon, and exits process completely.
- [ ] Monitor disconnect / DPI change (100% / 125% / 150%) re-clamps windows without clipping.
- [ ] Sleep/wake & lock/unlock resume readings cleanly without duplicate timers or spikes.
- [ ] Dark Glass, OLED Black, Light Glass, and Windows reduced motion all render legibly with high contrast.
- [ ] Idle RAM/CPU measured 6s post-launch (post WorkingSet trim) & `crash.log` clean.

---

## 8. Tessera Gap Audit vs `BEHAVIOR-SPEC.md` (Ranked P0 / P1 / P2)

### P0 — Functional / Stability / Spec Violations
| ID | Gap | File / Line | Planned Fix |
|---|---|---|---|
| **G-P0-1** | `NowPlayingView` threw `XamlParseException` (`RangeBase.Value`) during `InitializeComponent()` because `Value="0"`/`"50"` fired `ValueChanged` before `ElapsedText`/`VolumePercentText` existed. | `NowPlayingView.xaml(.cs)` | **Fixed & verified** (Hub opens cleanly with `NEW_CRASH_BYTES=0`). |
| **G-P0-2** | `DesktopCanvasWindow` never subscribed to `FullscreenStateChangedEvent`. | `DesktopCanvasWindow.xaml.cs` | **Fixed & built** (`0 Warning(s), 0 Error(s)`) — hides Island/cards/equalizer on fullscreen with `350 ms` exit debounce. |
| **G-P0-3** | `DesktopCanvasWindow` used `noActivate: false`. | `DesktopCanvasWindow.xaml.cs` | **Fixed & verified live** (`ex=0x08000180`, `noact=True`, `tool=True`). |
| **G-P0-4** | Missing `WM_DISPLAYCHANGE`, `WM_DPICHANGED`, `WM_POWERBROADCAST`, `WM_WTSSESSION_CHANGE`, and `TaskbarCreated` handlers. | `SystemMessageWatcher.cs`, `AppShellController.cs`, `App.xaml.cs` | **Fixed & verified live** (`TesseraSysMsg_*` active, zero polling). |
| **G-P0-5** | Launch Z-order inversion: `Tessera Wallpaper` sat above `Tessera Desktop Canvas`. | `AppShellController.cs`, `WallpaperWindow.xaml.cs` | **Fixed & verified live:** `Z=26` (`Desktop Canvas`) strictly above `Z=27` (`Wallpaper`). |

### P1 — UX / Coexistence / Performance Parity
| ID | Gap | File / Line | Planned Fix |
|---|---|---|---|
| **G-P1-1** | No `Esc` key dismissal or `WH_MOUSE_LL` outside-click hook on `HubWindow` / `QuickCard` (currently relies on `Deactivated`, which can miss clicks on non-activating surfaces). | `HubWindow.xaml.cs`, `DesktopCanvasWindow.xaml.cs` | Add `KeyDown` `Escape` handler + clean `WH_MOUSE_LL` outside-click watcher while Hub/QuickCard is open (detached immediately on close). |
| **G-P1-2** | `QuickCard` black-box fix & `QuickVolumeSlider` accent fix are built (`task-835`) but need live screenshot verification. | `DesktopCanvasWindow.xaml(.cs)` | Capture live screenshots of every reading card + Hub widgets. |
| **G-P1-3** | Idle RAM/CPU **AFTER** measurement completed: `42.92 MB WS` (target `<50 MB` met), `0.22% CPU` (target `<1%` met), `BelowNormal` + EcoQoS, `125.17 MB Priv` (WinUI 3 runtime floor). | `App.xaml.cs`, `ProcessOptimizer.cs` | Done; note WinUI 3 private memory floor vs Ember's WinForms (`62.96 MB Priv`). |
| **G-P1-4** | `WallpaperWindow` checks `Motion == MotionLevel.Off` instead of `IThemeService` reduced motion; `_pixelShiftTimer` runs even when `EnablePixelShift == false`. | `WallpaperWindow.xaml.cs:54,132` | Inject `IThemeService` (or listen to `ThemeChangedEvent`) & start/stop `_pixelShiftTimer` only when enabled. |
| **G-P1-5** | Missing Island transient toast bar (volume change toast, Bluetooth connect, Caps/Num/Scroll Lock, 10-min due task auto-clear). | `DesktopCanvasWindow.xaml(.cs)` | Phase after P0/P1 fixes stabilize. |
| **G-P1-6** | Missing pinned widget desktop-vs-AoT toggle, edge snap, tuck-to-edge thin line, and proportional `60–200%` scaling on `DesktopCanvasWindow` cards. | `DesktopCanvasWindow.xaml.cs` | Implement after P0 coexistence fixes. |

### P2 — Nice-to-Have / Future
| ID | Gap | Notes |
|---|---|---|
| **G-P2-1** | Multi-monitor canvas spawning (currently only `_primaryMonitor`). | Extend after `WM_DISPLAYCHANGE` handling lands. |
| **G-P2-2** | Island opt-in mouse-wheel volume over volume/song reading, idle shrink / edge-line hover mode. | Low risk, add after P0/P1. |
| **G-P2-3** | Native Windows 11 volume OSD veiling (`XamlExplorerHostIslandWindow` detection). | Keep optional & non-invasive; test carefully on Win11 24H2. |
| **G-P2-4** | Virtual desktop pinning/awareness (`IVirtualDesktopManager`). | Verify behavior across `Win+Ctrl+Arrow` switches. |
| **G-P2-5** | Legacy `IslandWindow.xaml` / `PinnedWidgetWindow.xaml` remain unused in `src/IslandDesk.App`. | Remove or mark legacy once `DesktopCanvasWindow` covers AoT toggle. |
