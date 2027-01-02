# IslandDesk — Product & Engineering Roadmap (Phases 2–5)

> **Scope:** This roadmap covers **Phases 2 through 5** of `IslandDesk`, building on the Phase 1 foundation defined in [PLAN.md](PLAN.md) and [ARCHITECTURE.md](ARCHITECTURE.md).
> **Core Constraints Preserved Across All Phases:**
> - **Plugin-first:** Every new widget implements `IWidget` in its own `IslandDesk.Widgets.<Name>` assembly and integrates with `IIslandReadingProvider`, `IReadingScheduler`, and `IEventBus`.
> - **Budget & Safety:** Island-only idle target remains **< 50 MB RAM / < 1% CPU**; heavy engines (Live Wallpaper, Game Overlay, Bluetooth MAP) are **opt-in / lazy-loaded** and never run when disabled.
> - **No admin rights, no game process injection, local-only privacy.**

---

## Phase Overview

| Phase | Theme | Key Capabilities | Privilege / Risk Profile |
|---|---|---|---|
| **Phase 2** | Productivity, Environment & Desktop Layouts | Timer/Pomodoro, Weather, Calendar, System & Health Check, Rainmeter-style desktop widget layouts | Low risk; user-mode sensors + Win32 z-ordering |
| **Phase 3** | Connectivity, Workspace & Shell Utilities | Network, Bluetooth, Displays, Quick Launch, Shelf drag targets, Notifications | Medium; WinRT Notifications requires package identity/sparse package; DDC/CI varies by monitor |
| **Phase 4** | Live Wallpapers & Game Overlay | OLED-safe DX11/D2D shader/video/HTML wallpapers, Wallpaper Maker, Photos, ETW/PresentMon Game Overlay, Sessions, Crosshair | High; Windows 11 24H2 `WorkerW` changes & ETW `Performance Log Users` permission |
| **Phase 5** | Audio, Teleprompter & Phone Integration | Voice Memos, Cue Card (capture-excluded), Phone Texts (Bluetooth MAP/PBAP), Accessibility/i18n/Licensing | Highest external variance; iOS/Android Bluetooth MAP/PBAP OEM differences |

---

## Phase 2 — Productivity, Environment & Desktop Widget Layouts

### 2.1 Rainmeter-Style Floating Desktop Widget Layouts
Phase 1 introduces Pinned Widget Windows (pop-out, corner resize 60–200%, edge snap). Phase 2 elevates them into persistent **Rainmeter-style desktop layouts**:
- **Desktop Layer Mode:** Option per pinned widget to sit **above desktop icons and below normal application windows** (instead of always-on-top), creating a clean ambient dashboard that never obscures active work.
- **Edge-Tucking & Thin-Row Fold:** Drag a pinned widget to a screen edge to tuck it into a thin hover-expandable strip; collapse widgets into a single compact horizontal bar.
- **Multi-Monitor Layout Profiles:** Save and restore widget positions, scales, and visibility per monitor topology (e.g., *Laptop Only*, *Desk Dual-Monitor*, *Gaming*). Automatically re-apply when monitors reconnect.
- **Uniform Glass & Accent Integration:** All desktop widgets inherit `ThemeTokens` (dark translucent glass, True Glass blur, or accent tint) so wallpaper motion bleeds through consistently.

### 2.2 Upcoming Widgets (Phase 2)
1. **Timer / Stopwatch / Focus (`IslandDesk.Widgets.Timer`)**
   - Natural-language duration input (`5:00`, `90s`, `1h 20m`) + one-click presets (`5`, `10`, `25`, `45 min`).
   - Millisecond stopwatch with lap list.
   - **Focus / Pomodoro mode:** 25 min work / 5 min break with auto-start option and quiet chime.
   - **Island Reading:** Live countdown (`14:32` / `Done`) via `IIslandReadingProvider`.
2. **Weather (`IslandDesk.Widgets.Weather`)**
   - Current condition, feels-like, high/low, wind, humidity, hourly strip, and 7-day temperature-range bars.
   - **Privacy-first location:** Bundled offline city index (~65,000 cities) so typed locations resolve locally; only coordinates are sent to the forecast provider (e.g., Open-Meteo), and the last forecast is cached locally in SQLite with timestamp. Off by default.
   - **Island Reading:** Condition icon + temperature.
3. **Calendar (`IslandDesk.Widgets.Calendar`)**
   - Minimal month grid with event dots, today highlight, upcoming agenda list, and quick event creation (one-off/repeating, reminders up to 1h prior).
   - Read-only `.ics` file import and private `webcal://` / HTTPS calendar subscription.
   - **Meeting Join Pill:** Detects Teams, Zoom, Google Meet, and Discord links and surfaces a one-click **Join** action on the Island 10 minutes before start.
4. **System, Health Check & System Info (`IslandDesk.Widgets.System`)**
   - **System:** CPU, RAM, GPU, and battery cards with live sparklines, load bars, clocks, power draw, temperatures, drive temps, fan RPM, and uptime.
   - **Heat Warning:** Island turns red and names the hot component if a sensor crosses `95°C`.
   - **Health Check:** `/100` score with itemized deductions (storage space, memory pressure, thermals, startup bloat, battery wear) and a transparent **Tune-Up** preview that lists exact temp files before removal.
   - **System Info & Process List:** Copyable hardware summary sheet; per-app CPU/RAM/GPU list with force-close for hung apps.

### 2.3 Technical Feasibility & Windows API Notes (Phase 2)
- **Desktop-Layer Z-Ordering (Rainmeter-style):**
  - Classic `HWND_BOTTOM` via `SetWindowPos` keeps a window below normal windows, but `Win+D` (Show Desktop) minimizes all non-owned top-level windows. To survive `Win+D`, either handle `WM_WINDOWPOSCHANGING` to reject minimization when in desktop mode, or parent/associate cleanly with `Progman` without breaking DPI/input. Test across Windows 10 and Windows 11 24H2+.
- **Hardware Telemetry (No Admin Preferred):**
  - **CPU/RAM/Disk/Network:** Win32 `GetSystemTimes`, `GlobalMemoryStatusEx`, and PDH (`PdhOpenQuery` / `PdhAddEnglishCounter`) work in standard user mode with low overhead when sampled via `IReadingScheduler`.
  - **GPU:** DXGI (`IDXGIAdapter3::QueryVideoMemoryInfo`) + D3DKMT (`D3DKMTQueryStatistics`) for utilization/VRAM; NVML (`nvml.dll`, ships with NVIDIA driver) and AMD ADLX for temps/clocks/power without admin.
  - **CPU/Board/Fan Temps:** Windows does not expose CPU package temp via standard user-mode Win32 APIs (`MSAcpi_ThermalZoneTemperature` via WMI is often unimplemented or requires elevation). Feasible options: (a) read vendor/ACPI zones where available, or (b) ship an optional signed LibreHardwareMonitor-style user-mode/service helper only if the user enables temperature readings—keeping core `IslandDesk` admin-free.

---

## Phase 3 — Connectivity, Workspace & Shell Utilities

### 3.1 Upcoming Widgets (Phase 3)
1. **Network (`IslandDesk.Widgets.Network`)**
   - Wi-Fi toggle, nearby network list, one-click join for saved profiles.
   - Live down/up throughput, continuous ping (ms) + packet loss %, local IP / gateway / DNS with click-to-copy.
   - On-demand speed test retaining the last 10 results in SQLite.
   - **Island Reading:** Live throughput or ping/Wi-Fi signal.
2. **Bluetooth (`IslandDesk.Widgets.Bluetooth`)**
   - Paired devices list with battery % where reported (including Apple AirPods 10%-step battery reporting).
   - One-click connect/disconnect for audio devices; scan & pair nearby devices.
   - **Island Transient Toast:** Device name + battery % on connect (e.g., earbuds/controllers).
3. **Displays (`IslandDesk.Widgets.Displays`)**
   - Visual monitor arrangement, set primary display, duplicate/extend/second-screen-only switcher.
   - Per-display brightness slider, including external monitors via DDC/CI where supported.
4. **Quick Launch (`IslandDesk.Widgets.QuickLaunch`)**
   - Pinned apps, Steam/installed games, folders, and 8 preloaded Windows utilities (Task Manager, Device Manager, Sound Settings, etc.).
   - Also powers Hub search results for launching apps/games directly.
5. **Shelf & Drag Targets (`IslandDesk.Widgets.Shelf`)**
   - Drag files onto the Island or Shelf widget to stash them temporarily across workspaces, then drag out later.
   - **Instant Drop-Target Actions:** Drop onto action chips to *shrink image*, *convert to JPG*, *zip archive*, or *copy full path*—always preserving originals.
   - **Island Reading:** Stashed file count.
6. **Notifications (`IslandDesk.Widgets.Notifications`)**
   - Unified notification feed mirroring Windows toasts; click item to focus/launch source app.
   - **Do Not Disturb (DND):** `30 min` / `1 hour` / daily schedule with per-app allowlist exceptions.
   - **Island Reading:** Unread notification count.

### 3.2 Technical Feasibility & Windows API Notes (Phase 3)
- **Network:** Native Wi-Fi API (`WlanOpenHandle`, `WlanEnumInterfaces`, `WlanGetAvailableNetworkList`, `WlanConnect` in `wlanapi.dll`) + `NetworkInterface.GetAllNetworkInterfaces()` / `IPGlobalProperties` for throughput and DNS/gateway. Fully supported in standard user mode.
- **Bluetooth & Battery:**
  - WinRT `Windows.Devices.Bluetooth.BluetoothDevice` / `BluetoothLEDevice` + `DeviceInformation.FindAllAsync` for pairing and connection state.
  - Battery %: Windows PnP device property `DEVPKEY_Bluetooth_DeviceAddress` + `{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2` (HFP battery level) or GATT Battery Service (`0x180F`) for BLE devices. AirPods battery requires parsing Apple BLE manufacturer-specific advertisement packets (`0x004C`, type `0x07`) when paired/nearby—feasible via `BluetoothLEAdvertisementWatcher`.
- **Displays & Brightness:**
  - `QueryDisplayConfig` / `SetDisplayConfig` (CCD APIs) for topology, primary display, and extend/duplicate modes.
  - `Dxva2.dll` (`GetNumberOfPhysicalMonitorsFromHMONITOR`, `GetMonitorBrightness`, `SetMonitorBrightness`) for external DDC/CI brightness; WMI `WmiMonitorBrightnessMethods` for internal laptop panels. Note: some monitors/docks disable DDC/CI or throttle rapid writes—debounce slider updates (150 ms).
- **Notifications (`UserNotificationListener`):**
  - `Windows.UI.Notifications.Management.UserNotificationListener` **requires package identity** (MSIX or an unpackaged app with a Sparse Package / External Location manifest). Phase 1 runs unpackaged; to unlock Phase 3 Notifications cleanly, package `IslandDesk.App` with MSIX or register a lightweight Sparse Package during install.
- **Shelf Drag-and-Drop:**
  - WinUI 3 `AllowDrop` + `DragOver` / `Drop` (`DataPackageView.GetStorageItemsAsync`) works for inbound drops; outbound drag-out to Explorer uses `DragStarting` with `DataPackage.SetStorageItems`. Note: elevated apps cannot drag-drop into non-elevated `IslandDesk` due to UIPI (expected Windows security boundary).

---

## Phase 4 — Custom OLED-Safe Live Wallpapers & Game Overlay

### 4.1 Custom OLED-Safe Live Wallpaper Engine
Designed for OLED and high-refresh desktop monitors where static elements risk burn-in and continuous GPU load drains battery.

- **Rendering Architecture:**
  - Hardware-accelerated **DirectX 11 / Direct2D (Win2D / Vortice.Windows)** swap-chain surface hosted behind desktop icons.
  - **Supported Sources:**
    1. *Built-in procedural shaders* (HLSL pixel shaders): liquid silk, marbled ink, ink in water, acrylic pour, shot silk, aurora, smoke—driven by `ThemeTokens`, current album cover palette, or 6 custom colors.
    2. *User Video & Animated Images:* MP4/WebM/MKV via **Media Foundation** hardware decode; animated GIF/APNG/WebP. Optional audio mute/unmute.
    3. *Local HTML5 Wallpapers:* Sandboxed **WebView2** instance loading local folders (`index.html`), with **all external network requests blocked by default** unless explicitly whitelisted per wallpaper.
- **OLED Burn-In Protection (First-Class):**
  - **Subtle Pixel Shift:** Periodically shifts the rendered surface/overlay elements by 1–3 px along a gentle Lissajous/circular path every few minutes so subpixels wear evenly.
  - **Peak Luminance & ABL Guard:** Optional OLED-safe mode clamps peak white luminance, favors deep `#000000`–`#121018` blacks, and dims static UI/clock layers when idle.
  - **Idle Fade-to-Black:** Configurable inactivity timer that smoothly fades the wallpaper to pure black (`#000000` = 0 nit on OLED) until mouse/keyboard input resumes.
- **Auto-Pause & Performance Controls:**
  - Immediately pauses rendering (0% GPU) when: a fullscreen app or game is active (`SHQueryUserNotificationState` / foreground rect), running on battery or Battery Saver, or remote desktop is active.
  - Per-monitor assignment: *Same across all*, *Spanned*, or *Independent per monitor*.
  - Configurable frame rate cap (`15 FPS` up to display refresh) and quality preset (`Low`–`Ultra`).
  - **GPU Capability Gate:** Runs a quick DX11 feature-level & frame-time check before enabling so weak/virtual GPUs fall back gracefully to static/crossfade images.
- **Wallpaper Maker & Photos Widget:**
  - **Wallpaper Maker (`IslandDesk.Widgets.WallpaperMaker`):** Visual compositor supporting up to **24 layers** (images, custom text, live clock, shader effects like snow/aurora). Each layer supports independent *drift*, *sway*, *spin*, or *still* motion.
  - **Photos (`IslandDesk.Widgets.Photos`):** Folder-backed photo frame with ordered/shuffled slideshow, fade/slide/zoom transitions, one-click *Set as Wallpaper* (with Undo), and one-click *Extract Accent Color* to retheme the Island & Hub.

### 4.2 Game Overlay, Sessions & Crosshair
- **Zero-Injection Architecture:**
  - Rendered in a separate borderless, topmost, click-through (`WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE`) Direct2D/WinUI window—**never injects DLLs into game processes**, avoiding anti-cheat bans.
  - Works over Borderless Fullscreen and Windowed games (legacy Exclusive Fullscreen requires Borderless, matching Windows DWM behavior).
- **Real-Time Metrics & Layout:**
  - **Core:** FPS, 1% low, 0.1% low, max frame time, live hairline frame-time graph.
  - **Details / Details+:** GPU/CPU load, clocks, power, VRAM/RAM, stutter count, bottleneck limiter, per-core activity, drive/VRAM/board temps, fans, PCIe link, disk/network throughput.
  - 6 screen positions, 3 sizes, Clear/Glass/Solid backing, per-row visibility toggles.
  - **OLED Care:** Shifts overlay content by a few pixels every **3 minutes**.
  - **Benchmark Card:** `Ctrl+Alt+S` captures and copies a summary image of the last 60 seconds.
- **Sessions, Profiles & Crosshair:**
  - **Sessions (`IslandDesk.Widgets.Sessions`):** Automatically logs game duration, average/1% low FPS, smoothness score, and peak temperatures in SQLite. Displays run-history charts, personal bests, and driver-change annotations.
  - **Per-Game Profiles:** Auto-apply overlay preset, crosshair, Island visibility, and **Quiet Mode** (queues notifications during play and summarizes count on exit) when a known game executable launches.
  - **Crosshair (`IslandDesk.Widgets.Crosshair`):** 5 shapes, 7 colors, adjustable size/gap; `Ctrl+Alt+X` toggle; off by default.

### 4.3 Technical Feasibility & Windows API Notes (Phase 4)
- **Desktop Wallpaper Host (`WorkerW` on Windows 10 & Windows 11 24H2+):**
  - Standard technique sends `0x052C` to `Progman` to spawn a `WorkerW` window behind `SHELLDLL_DefView`.
  - **Critical Caveat (Windows 11 24H2+):** Microsoft refactored `Progman` / `WorkerW` layering in Windows 11 24H2 (`SHELLDLL_DefView` is now a direct child of `Progman` in some builds, and `WorkerW` behaves differently). The wallpaper host must detect the OS build and fall back to parenting directly to `Progman` at the bottom z-order behind `SHELLDLL_DefView` (verified with `EnumChildWindows` + `SetWindowPos`) rather than assuming the legacy `WorkerW` sibling structure.
- **Video & WebView2:**
  - Media Foundation (`IMFMediaEngine` with DXGI device manager) decodes H.264/HEVC/AV1 directly to a D3D11 texture with minimal CPU.
  - WebView2 (`CoreWebView2.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All)`) allows intercepting and blocking all non-`file://` / non-virtual-host requests for offline HTML wallpaper safety.
- **ETW / PresentMon FPS Capture:**
  - Subscribing to `Microsoft-Windows-DxgKrnl` ETW events (`Present` / `Flip` / `Blit` events) via `Microsoft.Diagnostics.Tracing.TraceEvent` or embedding **PresentMonService / PresentMonAPI** yields accurate FPS and frame times without DLL injection.
  - **Privilege Note:** Real-time kernel/DXGK ETW sessions require either Administrator privileges *or* membership in the **`Performance Log Users`** local group (or a one-time scheduled/service helper). Prompt the user once when enabling FPS capture to grant `Performance Log Users` or enable the helper, while keeping the rest of `IslandDesk` unprivileged.

---

## Phase 5 — Voice Memos, Cue Card, Phone Texts & Platform Polish

### 5.1 Voice Memos & Cue Card
1. **Voice Memos (`IslandDesk.Widgets.VoiceMemos`)**
   - Record, pause, resume, playback, and rename individual audio files stored under `%LocalAppData%\IslandDesk\Memos\`.
   - **Island Mic Indicator:** Displays an active recording pill/dot on the Island whenever capture is running.
   - **Crash-Safe Finalization:** Streams PCM/AAC data incrementally and writes/updates chunk headers periodically; if `IslandDesk` crashes or loses power, the next launch detects unfinalized temp headers and repairs/finalizes the playable `.wav`/`.m4a` file automatically.
2. **Cue Card / Teleprompter (`IslandDesk.Widgets.CueCard`)**
   - Top-center scrolling text strip positioned directly under the webcam for natural eye-line during calls/recordings.
   - Smooth scroll speed (`60–300 WPM`), `Ctrl+Alt+Space` global pause/resume.
   - **Capture Exclusion (Windows 11):** Automatically hidden from OBS, Teams, Zoom, and Windows screenshots/recordings.
   - Suppresses Island notification chimes/toasts while actively rolling.

### 5.2 Phone Texts (`IslandDesk.Widgets.Phone`)
- **Zero-Phone-App Architecture:** Connects to iPhone or Android over standard Bluetooth profiles—nothing to install on the phone. Off by default until enabled.
- **Features:**
  - Conversation list with contact names/photos, unread badge, relative timestamps; segmented toggle for *Messages* / *Contacts*.
  - Read and send replies, start new message to contact or typed number, persistent drafts across restarts.
  - **2FA One-Click Copy:** Detects verification/sign-in codes in incoming messages and surfaces a one-click Copy button.
  - **Island Privacy Mode:** Optional sender-only toast (hides message body) with *Reply* / *Mark read* actions.
  - **Encrypted Local Retention:** DPAPI-encrypted cache with configurable retention (*Until restart*, *7 days*, *30 days*, or *Forget All*).
- **Known Platform Limits (Documented in UI):**
  - Voice calls remain on the phone; MMS attachments display as text placeholders; group chats are readable but replies must be sent from the phone; iOS does not sync outbound messages sent directly from the iPhone; Android MAP compliance varies by OEM/Messages app.

### 5.3 Accessibility, Localization & Optional Licensing
- **Accessibility:** Support Windows text scaling up to `225%`, Windows High Contrast themes, `UIA` AutomationProperties across Island, Hub, Settings, and all widgets, and full keyboard navigation (`Tab` / arrows / `Enter` / `F6` to pinned widgets / `Esc`).
- **Localization:** Resource-based `.resw` string tables targeting 11+ languages (EN, DE, ES, FR, JA, KO, PL, PT-BR, RU, TR, ZH-CN).
- **Optional Licensing & Updater:** If a paid tier is introduced, use offline-verifiable Ed25519-signed license keys (2-PC activation) verified periodically, with zero telemetry and full free-tier functionality offline.

### 5.4 Technical Feasibility & Windows API Notes (Phase 5)
- **Voice Memos:** WASAPI (`IMMDeviceEnumerator` + `IAudioClient` + `IAudioCaptureClient`) for low-latency capture; Media Foundation `IMFSinkWriter` for AAC/M4A encoding or direct WAV header patching for crash recovery.
- **Cue Card Capture Exclusion:** `SetWindowDisplayAffinity(hwnd, WDA_EXCLUDEFROMCAPTURE)` (available Windows 10 2004+, most reliable on Windows 11) excludes the HWND from `BitBlt`, `PrintWindow`, and Desktop Duplication / Windows Graphics Capture APIs.
- **Bluetooth MAP & PBAP (Highest-Risk Feature):**
  - Uses WinRT `RfcommDeviceService` to connect to **MAP MAS** (`0x1132`) for SMS/MMS access/sending and **PBAP PSE** (`0x112F`) for contacts, implementing OBEX (`CONNECT`, `GET`, `PUT`, `SET_PATH`) + `bMessage` / `vCard` parsers.
  - **Reality Check:** Windows' built-in Bluetooth stack allows user-mode RFCOMM connections to paired phones, *provided* the user grants Bluetooth "Show notifications" / "Contacts" permissions on iOS/Android during pairing. However, iOS restricts MAP to connected sessions and drops historical sync on disconnect, and some Android OEMs (or RCS chats) do not expose messages over MAP. Expect significant per-device testing and clear user-facing diagnostics/onboarding.

---

## Performance, Animation Smoothness & Quality Risks

### 1. Keeping Animations 60–144 Hz GPU-Composited
- **Use WinUI Composition (`Microsoft.UI.Composition`) / `DirectComposition` over XAML `Storyboard`s:**
  - Island pill morphs (expand/collapse, transient toast drop-downs), equalizer bars, marquee scrolling, and pinned-widget edge-tucks should animate `Compositor` properties (`Offset`, `Scale`, `Size`, `Opacity`, `Clip`) on the DWM render thread (`dwm.exe`)—never layout properties (`Width`, `Height`, `Margin`) on the UI thread.
  - Set `EnableDependentAnimation = false` (default) and avoid software-rendered `BitmapEffect` or per-frame XAML `Canvas` invalidation.
- **VSync & High-Refresh Pacing:**
  - Composition animations automatically pace to the monitor's current refresh rate (60–240 Hz).
  - For custom DirectX/Direct2D surfaces (Live Wallpapers, Game Overlay graphs, sparklines), drive frames via `IDXGISwapChain3::GetFrameLatencyWaitableObject` or `CompositionDrawingSurface` rather than `DispatcherTimer` ticks, and cap wallpaper FPS independently from UI chrome.
- **Motion-Level & Reduced-Motion Compliance:**
  - Respect `MotionLevel` (`Off`, `Calm`, `Normal`, `Lively`) and Windows `SPI_GETCLIENTAREAANIMATION` / `UISettings.AnimationsEnabled` so `Off` snaps transitions to `0 ms` and stops equalizer/marquee loops.

### 2. Avoiding UI-Thread Stalls & GC Spikes
- **Zero Blocking I/O on the UI Thread:**
  - All `IIslandReadingProvider.PollAsync` calls, PDH/WMI/DXGI queries, SQLite reads/writes, `.ics` parsing, and Bluetooth RFCOMM/OBEX operations must run on background `Task` threads and marshal only immutable `ReadingValue` / view-model snapshots to `DispatcherQueue`.
- **Coalesced Scheduling & Backpressure:**
  - `IReadingScheduler` runs a single timer loop and skips providers whose readings are hidden, collapsed, or off-screen.
- **Low-Allocation Hot Paths:**
  - Reuse `byte[]` / `ArrayPool<T>` buffers for audio capture, ETW frame-time ring buffers, and network throughput samples.
  - Decode album art and Photos slideshow images at exact display pixel dimensions (`DecodePixelWidth` / `DecodePixelHeight`) with a bounded LRU cache so large 4K covers never bloat the managed or native heap.
  - Dispose `IWidget` views (`OnDeactivate()`) when switching Hub tabs or closing pinned windows to release XAML visual trees and GPU textures promptly.

### 3. Staying Under the `< 50 MB` Idle RAM / `< 1%` CPU Budget
- **Strict Lazy-Loading & Process Isolation:**
  - Island-only idle state loads only `Core`, `Platform.Windows`, `Theming`, `Storage` (settings), and the Island pill window. Hub, widgets, Live Wallpaper DX11/WebView2 surfaces, and ETW listeners are **not instantiated** until opened or enabled.
  - WebView2 (HTML wallpapers) and heavy hardware-sensor/ETW modules should be isolated or torn down completely when toggled off so their working set drops to `0 MB`.
- **Idle Working-Set Discipline:**
  - Avoid keeping hidden XAML `Window`s or large `SoftwareBitmap`s resident when the Hub is closed; trim or release transient caches on `WM_POWERBROADCAST` / idle transitions.

### 4. OLED Burn-In & Pixel-Shift Safeguards
- **Subtle Pixel Shift:**
  - Live Wallpapers and the Game Overlay shift their rendered origin by `1–3 px` along a slow cyclic path every `3 minutes` to prevent static subpixel wear.
  - Island pill (when permanently visible on a fixed monitor) supports an optional idle *ember/edge-line* shrink or subtle `1–2 px` drift.
- **Luminance & True-Black Discipline:**
  - Default dark glass (`#17141D`–`#211C2B`) and optional OLED-safe wallpaper clamping avoid sustained high-nit white blocks; idle fade-to-black drops OLED pixels to `0 nit`.
- **Auto-Pause Triggers:**
  - Immediately halt shader/video/HTML wallpaper loops on fullscreen apps, active games, battery saver, or display-off (`GUID_CONSOLE_DISPLAY_STATE`).

### 5. Windows Edge Cases & Resilience
- **Per-Monitor DPI Changes (`WM_DPICHANGED`):**
  - All top-level windows (Island, Hub, Pinned Widgets, Game Overlay, Cue Card) must be `PerMonitorV2` DPI-aware, recompute bounds/scale factors on `WM_DPICHANGED`, and re-snap to monitor work areas when displays are added, removed, or re-scaled (`WM_DISPLAYCHANGE`).
- **Fullscreen, Sleep/Wake & Session Lock:**
  - Re-evaluate fullscreen state (`SHQueryUserNotificationState` + foreground rect) on `EVENT_SYSTEM_FOREGROUND` and `EVENT_OBJECT_LOCATIONCHANGE`, not tight polling.
  - Handle `WM_POWERBROADCAST` (`PBT_APMSUSPEND` / `PBT_APMRESUMEAUTOMATIC`) and `WTS_SESSION_LOCK` / `UNLOCK` to pause timers/wallpapers/Bluetooth sessions cleanly and re-sync clocks, media, and display layouts on wake.
- **Taskbar Restore Guarantees:**
  - `IslandDesk.Watchdog` monitors the main PID and restores `Shell_TrayWnd` + all `Shell_SecondaryTrayWnd` instances immediately on crash, force-kill, or unhandled exception; `IslandDesk.App` also restores taskbars on `AppDomain.UnhandledException`, `ProcessExit`, and `WM_ENDSESSION` (shutdown/logoff).

---

## Cross-Phase Technical Risk & Dependency Summary

| Feature Area | Primary Windows APIs | Main Technical Risk | Mitigation |
|---|---|---|---|
| **Desktop Widget Layer** | `SetWindowPos`, `WM_WINDOWPOSCHANGING` | `Win+D` minimizes desktop widgets | Intercept minimize/pos-changing in desktop mode |
| **System / Temp Sensors** | PDH, DXGI, NVML/ADLX | CPU/board temps often need kernel driver | Keep core admin-free; make advanced temp helper optional |
| **Notifications Feed** | WinRT `UserNotificationListener` | Requires package identity | Add Sparse Package / MSIX identity in Phase 3 |
| **Live Wallpaper Host** | DX11/D2D, `Progman`/`WorkerW`, Media Foundation, WebView2 | Win11 24H2 `WorkerW` hierarchy change | OS-build-aware `Progman` child parenting + GPU capability gate |
| **Game Overlay FPS** | ETW `Microsoft-Windows-DxgKrnl` / PresentMon | Requires `Performance Log Users` or admin | One-time guided permission prompt; zero DLL injection |
| **Cue Card Privacy** | `SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)` | Older Win10 builds show black box | Gate capture exclusion to Win10 2004+ / Win11 |
| **Phone Texts** | Bluetooth RFCOMM + OBEX (MAP `0x1132`, PBAP `0x112F`) | iOS/Android OEM & RCS MAP gaps | Opt-in beta flag, clear capability matrix, DPAPI-encrypted cache |

---

## Naming Ideas (Product Rebrand Candidates)

12 original product name candidates for `IslandDesk`, grouped by aesthetic vibe:

### Minimal / Glass *(iOS-style glassmorphism & OLED elegance)*
- **Vitro** — From Latin *vitrum* (glass); crisp, technical, evokes translucent floating panes.
- **Nacre** — Mother-of-pearl iridescence over deep true-black OLED surfaces.
- **Silica** — Pure glass and silicon; clean, understated, and modern.
- **Pane** — Architectural and direct; evokes borderless glass widget surfaces.

### Cosmic / Island *(floating pill, ambient glow, OLED depth)*
- **Atoll** — A floating ring-island in a dark sea; mirrors the top-center pill and surrounding desktop.
- **Penumbra** — Soft ambient glow around a dark OLED core.
- **Corona** — A luminous halo framing a deep-black center.
- **Lagoon** — Calm, fluid, and luminous; pairs naturally with liquid-silk live wallpapers.

### Tactile / Desk *(Rainmeter-style modularity & desktop craft)*
- **Tessera** — Individual glass tiles (widgets) that snap together into a cohesive desktop mosaic.
- **Plinth** — An architectural floating base for widgets, tools, and readings.
- **Loom** — Weaving shaders, widgets, and system telemetry into one unified surface.
- **Folio** — A curated, tactile workspace for notes, timers, media, and ambient controls.

