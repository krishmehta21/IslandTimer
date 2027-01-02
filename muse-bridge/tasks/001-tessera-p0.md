# Task 001 — Tessera P0 fixes (from Muse)

Source: your Ember behavior spec + Tessera gap audit, 2 Jan 2027.
Idle working set is already ~42.92 MB / 0.22% CPU. Do not regress that.

## Fix, in this order
1. **G-P0-2** — `DesktopCanvasWindow` does not subscribe to `FullscreenStateChangedEvent`. Wire fullscreen step-aside so Island + pinned cards hide on fullscreen when `StepAsideOnFullscreen` is on (debounce ~300–500 ms on exit).
2. **G-P0-3** — `noActivate: false` in `WindowInteropService.ConfigureOverlayWindow` call. Switch to `WS_EX_NOACTIVATE` behaviour; verify focus is not stolen on launch, click, or `Win+D`.
3. **G-P0-4** — Handle `WM_DISPLAYCHANGE`, `WM_DPICHANGED`, `WM_POWERBROADCAST`, `WM_WTSSESSION_CHANGE`, and `TaskbarCreated` (Explorer restart) in `DesktopCanvasWindow` + `HubWindow`.
4. **G-P0-5** — Launch Z-order inversion: wallpaper sits above desktop canvas right after launch. Fix initial ordering, not just on first foreground event.

## Rules
- Original implementation only. No Ember code, assets, branding, or licensing bypass.
- No new Premium widgets until these P0s pass.
- Plan first, wait for Krish's approval before code changes if the plan changes scope.

## Verify (report real numbers, not claims)
- Build + tests pass; paste the summary lines.
- Focus-steal check: foreground window unchanged before/after launch.
- Fullscreen video (YouTube F11) and a fullscreen game: Island steps aside, returns within ~500 ms.
- Idle RAM/CPU 6s post-launch: before vs after (target: stay <50 MB working set, <1% CPU).
- Screenshots of Island + Hub after fixes.

## Report back
Use the `bridge_write_report` tool: name `001-tessera-p0-report.md`.
Include: what changed per gap, files touched, build/test output, RAM/CPU before-after, screenshots taken, anything left unverified — say so plainly.
