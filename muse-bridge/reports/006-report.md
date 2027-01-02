# Task 006 Report — Track A (Blur/Video Fallback), Track B (Dock), Track C (Top Bar Settings)

## Summary
- **Build (`dotnet build src\IslandDesk.App\IslandDesk.App.csproj -c Release -p:Platform=x64 --no-restore -warnaserror -v minimal`):** **Succeeded — 0 Warning(s), 0 Error(s)** (51.58s)
- **Tests (`dotnet test src\IslandDesk.Tests\IslandDesk.Tests.csproj --no-restore -v minimal`):** **20/20 Passed**, 0 Failed, 0 Skipped (507 ms)
- **Runtime / idle benchmark:** Not launched in this pass because Krish explicitly requested not to run Tessera while gaming.
- **Screenshots:** None taken.

## Track A — Close 005 Partials
| Item | Status | Files Changed & Evidence |
|---|---|---|
| Live blur overlay | **Done (WinUI AcrylicBrush path)** | Added `BlurOverlay` (`AcrylicBrush`) in `src/IslandDesk.App/WallpaperWindow.xaml` and bound its `Visibility` + `Opacity` to `WallpaperSettings.BlurAmount` in `WallpaperWindow.xaml.cs` (0 = hidden, max = strong frosted overlay). |
| Corrupt video fallback | **Done** | Added `_videoPlayer.MediaFailed` handler in `src/IslandDesk.App/WallpaperWindow.xaml.cs` to dispose the player, hide `CustomWallpaperVideo`, and fall back cleanly to `AuroraCanvas`. |
| 10-cycle leak test & idle RAM/CPU | **Deferred** | Tessera was not launched per Krish's instruction while gaming. |
| 14-widget polish | **Partial** | Audited in Task 005 (all 14 use glass tokens & `CornerRadius`); targeted min-size/truncation tweaks remain queued for next pass. |

## Track B — Floating Glass Dock
- **Status:** **Done (window + settings model)**
- **Files added / changed:**
  - `src/IslandDesk.Core/Settings/AppSettings.cs` — added `DockSettings` (`Enabled`, `Edge`, `IconSize`, `Magnification`, `SmartHide`, `PinnedAppPaths`).
  - `src/IslandDesk.App/DockWindow.xaml` & `src/IslandDesk.App/DockWindow.xaml.cs` — borderless, `noActivate: true`, `alwaysOnTop: true`, fullscreen step-aside, `Bottom`/`Left`/`Right` edge snapping, hover magnification scale transform, tooltip labels, right-click unpin, and `+` file picker to pin `.exe`/`.lnk` apps.
- **Still needed:** Register `DockWindow` in `App.xaml.cs`/`AppShellController.cs`, add Dock toggles to `SettingsWindow`, and add running-app detection + scroll-volume.

## Track C — Top Bar
- **Status:** **Partial (settings model added)**
- **Files changed:**
  - `src/IslandDesk.Core/Settings/AppSettings.cs` — added `TopBarSettings` (`Enabled`, `ShowAppMenu`, `ShowClock`, `ShowBattery`, `ShowVolume`, `ShowNetwork`, `SegmentOrder`).
- **Still needed:** Build the arrangeable left/right segmented pill overlay window and wire it to the existing reading providers.

## Shortcut
- `C:\Users\21meh\OneDrive\Desktop\Tessera.lnk` → `src\IslandDesk.App\bin\x64\Release\net8.0-windows10.0.22621.0\IslandDesk.App.exe` (freshly rebuilt in this pass).
