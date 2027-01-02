# Tessera (IslandDesk) — Phase 1 Manual Verification Checklist

Use this checklist to verify all Phase 1 functionality on Windows 10/11 after building `IslandDesk.App` and generating `resources.pri`.

## 1. Automated Pre-Flight Checks

- [ ] `dotnet test src/IslandDesk.Tests/IslandDesk.Tests.csproj -c Release` passes with 0 failures.
- [ ] `dotnet build src/IslandDesk.App/IslandDesk.App.csproj -c Release -p:Platform=x64` succeeds with 0 warnings and 0 errors.
- [ ] `.\scripts\generate-pri.ps1 -OutDir .\src\IslandDesk.App\bin\x64\Release\net8.0-windows10.0.22621.0` generates `resources.pri` in the output directory.
- [ ] Desktop shortcut `Tessera.lnk` launches `IslandDesk.App.exe` cleanly.

## 2. Island Pill (`IslandWindow`)

- [ ] Launch `IslandDesk.App.exe` (or `Tessera.lnk`) and verify the top-center pill appears (~38px tall DIP, DPI-scaled cleanly without clipping, rounded full pill, translucent glass + 1px border).
- [ ] Verify desktop-only Z-order:
  - [ ] When Desktop is active, the Island pill is visible at top-center.
  - [ ] When switching to another app window, the Island pill immediately moves behind the active app (`HWND_BOTTOM`, zero polling delay) rather than covering app titlebars.
- [ ] Verify readings appear in order (Now Playing when media is active, Battery %, Volume %, Clock).
- [ ] Start playing audio/video in Spotify, Edge, or another GSMTC-compatible player:
  - [ ] Track title appears in the Island pill.
  - [ ] Animated equalizer bars appear and animate while playing, and stop when paused.
- [ ] Click the Island pill:
  - [ ] Inline Quick Card expands smoothly below the pill with media controls (Prev/Play-Pause/Next), volume slider, mute button, Open Hub, and Settings buttons.
  - [ ] Dragging the volume slider updates Windows master volume live.
  - [ ] Clicking outside or clicking the pill header collapses it smoothly back to the pill.
- [ ] Press `Ctrl+Alt+H`:
  - [ ] Island pill hides; press `Ctrl+Alt+H` again to restore it.
- [ ] Open a fullscreen app/video/game:
  - [ ] Island pill steps aside (hides) automatically and reappears when exiting fullscreen.

## 3. Widget Hub (`HubWindow`)

- [ ] Press `Ctrl+Alt+W` (or click Open Hub):
  - [ ] Rounded dark glass Hub window opens with top readings strip, search box, 2-row widget icon rail, and utility buttons.
- [ ] Type `"calc"` or `"music"` or `"todo"` into the search box:
  - [ ] Widget icon rail filters dynamically via `IWidgetRegistry.Search`.
- [ ] Switch between all 3 widgets:
  - [ ] **Now Playing**: displays cover art, title/artist/album, seek bar, playback controls, and volume slider.
  - [ ] **Notes & Tasks**:
    - [ ] Notes tab: create a note, type text, verify autosave to `%LocalAppData%\IslandDesk\Notes\*.txt`, test search and Open Folder.
    - [ ] Tasks tab: add a task with Enter, test `+1h`/`Tonight`/`Tomorrow` reminder, check off, `+10 min` snooze, and Clear done.
  - [ ] **Calculator**: type an expression (`(12+8)*3`), press Enter, verify result and operator chaining (`+10`).
- [ ] Drag the Hub window by its top bar and close/hide with `Ctrl+Alt+W` or the close button.

## 4. Pinned Widget Windows (`PinnedWidgetWindow`)

- [ ] Click the **Pin / Pop-out** button in the Hub header:
  - [ ] Active widget opens in a borderless glass `PinnedWidgetWindow` on the desktop layer (behind active app windows by default).
- [ ] Drag the pinned window header near a monitor edge:
  - [ ] Window snaps cleanly to the screen edge within 16px.
- [ ] Drag the bottom-right resize grip:
  - [ ] Window resizes smoothly within bounds.
- [ ] Test **Always on Top** pin toggle (opt-in overlay above other windows), **Collapse/Expand** toggle, and **Close** button.
- [ ] Leave a widget pinned, restart `IslandDesk.App.exe`, and verify the pinned widget reopens at its saved monitor/position.

## 5. Settings & Taskbar Watchdog (`SettingsWindow`)

- [ ] Open Settings from the Hub gear button or Island flyout.
- [ ] Change Island **Pill size** (`Compact` / `Normal` / `Large`) and **Screen position**:
  - [ ] Island pill updates immediately without restart.
- [ ] Toggle **OLED True-Black Theme**, **Accent color** presets, and **Motion level**:
  - [ ] All open windows update live.
- [ ] Toggle **Hide Windows Taskbar** ON:
  - [ ] Taskbar hides across monitors and `IslandDesk.Watchdog.exe` is running.
  - [ ] Force-kill `IslandDesk.App.exe` in Task Manager and verify `IslandDesk.Watchdog.exe` restores the Windows taskbar automatically.
- [ ] Test **Export Settings**, **Import Settings**, and **Reset Defaults** (verifying notes & tasks are preserved).
