# Task 005 — Close task 003 partials (single monitor)

Context: task 003 report (commit 1bb628b) delivered distinct wallpaper
renderers + video mode, build 0 warnings/errors, tests 20/20. The items
below were partial/missing in that report and are NOT covered by task 004.
Run after 004 unless Krish reorders. Use /swarm + skills named in task 002.
No screenshots (Krish verifies visuals himself), no per-monitor work,
no cross-window swoosh. Original work only.

1. Wallpaper controls — wire them for real
   - SettingsWindow sliders for BlurAmount / TintStrength / AmbientIntensity
     and a file picker for CustomVideoPath, currently not wired in XAML.
   - Live-apply on change, persist, and reload correctly on restart;
     show current values; sane ranges/defaults (Tint 0.25, Ambient 0.85).
   - BlurAmount must actually blur the wallpaper/video layer, not only
     persist in WallpaperSettings. Tint/dim/ambient overlays verified
     against slider values, including 0 and max extremes.
   - Switching modes (AuroraSilk/CloudDrift/GradientWaves/StarParticles/
     CustomVideo/solid/custom image) from Settings applies immediately
     with no leftover layer, timer, or player from the previous mode.

2. Video wallpaper edge cases
   - Missing, moved, or corrupt CustomVideoPath: graceful fallback to a
     named default mode + visible status in Settings, never a black
     desktop or crash.
   - Loop + muted confirmed; pause/resume on fullscreen, battery saver,
     system pause, reduced motion re-verified after the Settings wiring;
     player disposed on mode switch/exit (no handle/RAM leak over
     10 switch cycles).

3. Aesthetics — 14 widgets (deferred entirely in 003, do not defer again)
   - Per-widget code-level polish pass: glass tokens consistent with the
     active look, 8pt spacing, no clipping at min/default/max pinned
     sizes, icon glyph audit (zero tofu), hero content present per widget.
   - Report a per-widget done/partial table (all 14 named). Anything that
     genuinely needs Krish's eyes goes in a short "needs visual check"
     list per widget — that list is the only deferral allowed, not the
     whole section.

4. Verification numbers (missing in 003)
   - Idle RAM + CPU measured, with method and duration, for: no live
     wallpaper, one animated mode, and CustomVideo. Target idle
     <50MB / <1% CPU; if over, report the number and the top contributor
     instead of rounding down.
   - Desktop shortcut: confirm Tessera.lnk target path + build timestamp
     is the latest build, not only that the .lnk exists.
   - Build 0 warnings/0 errors, tests all passing, exact commands + counts.

Report muse-bridge/reports/005-report.md: done/partial/missing per item
above, files changed, verification numbers, needs-visual-check list.
Do not claim task 003 complete until items 1-4 here are done or
explicitly partial with reasons.
