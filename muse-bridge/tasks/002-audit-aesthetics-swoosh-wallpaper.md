# Task 002 — Audit, aesthetics, swoosh, live wallpaper

Use /swarm agents per section. Use skills explicitly: winui-app, winui-design, winui-dev-workflow, winui-ui-testing, winapp-performance, winapp-ui-automation, ui-design-skills-pack Fluent/Glassmorphism/Liquid Glass, native-desktop-ui, anti-slop-design, frontend-design, unslop, impeccable, liquid-glass, spectral.js, glsl-studies, cloud-lab, canvas-ui, GSAP, pixelcore, anatomy.

## 1 Audit first
Verify v0.3.2 claims in code: 14 widgets, pin P0 fix, aesthetics redesign, swoosh, live wallpaper, 18 looks, launcher. List done/partial/missing/broken with file evidence. No screenshots, Krish verifies visually.

## 2 Aesthetics
Widgets looked horrible vs reel references: flat black, cramped, tofu icons, clipped. Frosted glass wallpaper through, specular rim, shadow, 8pt grid, 24px margins, type scale, hero artwork/numbers, layered inner cards radius 14-18 outer 22, consistent outline icons, no clipping/duplicates.

## 3 Magic swoosh
Widgets flow from/to Dynamic Island: pin flies out of pill/hub to desktop, unpin flies back into pill, hub<->pinned same surface, spring morph GPU 120Hz interruptible, reduced motion instant.

## 4 Live wallpaper
Gallery, shader wallpapers aurora/clouds/waves/particles, maker photo/video/shader blur/tint/ambient, looks change wallpaper+glass+accent, per-monitor, pause fullscreen/battery/reduced-motion, desktop layer, right-click passthrough, Win+D survive.

## Verify
Build warnings-as-errors, tests, pin/unpin no crash, idle <50MB/<1%, crash clean, update Desktop shortcut latest build. Original only, no copied assets/paywall cracking.

## Report
muse-bridge/reports/002-report.md per swarm agent done/partial/missing, files, numbers.
