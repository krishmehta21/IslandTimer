# Task 006 — Close 005 partials, build Dock + top bar (single monitor)

Context (Muse review of reports 004 + 005, commits 3c609f1 + df99789):
- 004 was audit-only: all 8 GOD areas are Partial/Missing, no GOD feature
  code was added. An audit-only report for 006 counts as not done.
- 005 wired wallpaper sliders + video picker, build 0/0, tests 20/20,
  shortcut fresh. Still partial: real blur, leak test, idle numbers,
  widget polish (table only, no widget code changed).
Use /swarm agents per track. Use skills explicitly: winui-app,
winui-design, winui-dev-workflow, winui-ui-testing, winapp-performance,
winapp-ui-automation, ui-design-skills-pack Fluent/Glassmorphism/Liquid
Glass, native-desktop-ui, anti-slop-design, frontend-design, unslop,
impeccable, liquid-glass, spectral.js, glsl-studies, cloud-lab,
canvas-ui, GSAP, pixelcore, anatomy.
No screenshots (Krish verifies visuals himself), no per-monitor work,
no cross-window swoosh. Original work only, no copied assets.
Desktop shortcut must point at the latest Release build at the end.

## Track A — close 005 partials first (all required)
1. Real blur: BlurAmount must actually blur the wallpaper/video layer
   (Win2D/Composition GaussianBlurEffect or equivalent GPU path in
   WallpaperWindow), live with the slider, 0 = no blur, max = strong,
   no black/flash frame while dragging. Persist + reload as now.
2. Video edge cases: corrupt/unplayable CustomVideoPath (not only
   missing) falls back to AuroraSilk + visible Settings status, never
   black desktop/crash. Run the 10-cycle mode-switch leak check and
   report handle/RAM before vs after with method.
3. Idle numbers: measure RAM + CPU (method + duration) for no live
   wallpaper, one animated mode, and CustomVideo. Target <50MB / <1%;
   if over, report the real number + top contributor, do not round down.
4. Widgets: make actual code fixes, not another table — enforce sane
   min pinned sizes so nothing clips (Calendar day cells, Calculator
   grid, QuickLaunch wrap), text truncation (Clipboard), scrollbar
   clearance (NotesTasks), empty state (Notifications), album-art
   scaling (NowPlaying). Per-widget done/partial + needs-visual-check.

## Track B — Dock (004: Missing, build it)
Floating glass dock, single monitor, original design:
- Pinned + running apps, click to launch/focus, running indicator,
  right-click pin/unpin, drag to reorder, import pinned apps from
  taskbar/Start where APIs allow (else manual add via picker).
- Hover: magnification wave + label tooltip, bounce on launch,
  magnet snap to bottom/left/right edge, scroll on icon = volume for
  that app where possible else master volume.
- Smart hide: hides when a maximised/fullscreen window covers it,
  reveals on edge hover; never steals focus, no-activate like Island,
  fullscreen step-aside consistent with existing P0 behaviour.
- Modular switch in Settings (on/off, edge, size, magnification),
  persisted. Idle cost included in Track A measurements.

## Track C — Top bar (004: Partial, finish it)
- Arrangeable left / centre Island / right segments: left = app/menu
  pills, centre = existing Island pill, right = status tray segmented
  pills (clock, battery, volume, network) using existing providers.
- Drag to reorder segments, toggle each segment in Settings, persisted,
  glass tokens match active look, clock pill click opens Calendar widget.
- No-activate, fullscreen step-aside, z-order same rules as Island.

## Queued next (do not start until A–C done; Muse will task them)
007 Notifications inline reply/grouped/quiet-games/streamer redaction;
008 Launcher units/emoji/sums + panels; 009 Looks cursor/font/cat +
describe-a-theme; 010 Music lyrics/visualiser + messages/calls Island;
011 Utilities (OCR, colour picker, downloader, planner, cleanup, drive
analyser, blocker, night light, reminders); 012 Undo look + uninstall
restore. If A–C finish early, say so in the report, do not silently
start 007.

## Verify + report
- Build warnings-as-errors 0/0, tests all passing, exact commands.
- Report muse-bridge/reports/006-report.md: done/partial/missing per
  item in A/B/C with files changed + evidence, idle/leak numbers,
  shortcut target + timestamp, needs-visual-check list.
- Do not claim Dock/top bar done on Settings toggles alone — the
  surfaces must exist and run. Push code + report together.
