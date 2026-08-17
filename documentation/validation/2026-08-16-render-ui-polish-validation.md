# Render readability and responsive UI polish validation

- Date: 2026-08-16
- Configuration: Release
- Outcome: automated gate passed; target-GPU and high-DPI operator confirmation remains
- Scope: contour palette roles, all-mode surface shading, footer reflow, and button sizing/states

## Reported behavior

Operator review confirmed the preceding zoom-stable occlusion and smooth-camera work, then found
four presentation gaps:

1. Dark-theme hidden contours had changed from the preferred muted blue to pink. Light theme
   needed bright pink visible contours but a different muted hidden-line color.
2. Hole walls, cut faces, countersinks, and bevels appeared too flat in several surface modes.
3. Footer lifecycle and progress text could crop, including the percentage at large fonts and the
   right-edge lifecycle state at constrained widths.
4. Modal and command captions could outgrow their buttons, while hover/pressed colors could make
   text blend into the background.

No geometry, parser, canonical builder, mesh topology, countersink construction, export mesh, or
cache identity change was authorized for this pass.

## Implemented contract

### Contours and surface readability

- Light theme uses bright pink visible contours (`#C00078`) and muted green hidden/X-ray contours
  (`#3F8F6D`).
- Dark theme retains bright yellow visible contours (`#F2D15C`) and uses muted blue hidden/X-ray
  contours (`#6695B0`).
- Translucent Blue keeps an independent blue material palette. Contour changes cannot recolor it.
- The zero-bias, strict-depth visible pass and projected-AABB clip planes remain unchanged, so
  zoom cannot promote an occluded contour into the visible style.
- Light Grey, Colored Faces, and Translucent Blue now share a bounded normal-based form tone;
  Metal Material retains its stronger diffuse/specular treatment. This adds only scalar shader
  work and no texture, shadow map, geometry pass, or semantic-face buffer.
- Shading separates surfaces with different normals. Coplanar prepared floors continue to rely on
  physical depth and boundary contours rather than an invented inner-face classification.

### Footer and buttons

- Footer percentage height derives from the active font plus rendering safety instead of half a
  line. Determinate work shows an integer percentage; indeterminate work says `Working`.
- Lifecycle and progress surfaces stack into dedicated rows when width is constrained and return
  to the compact arrangement when widened. `TextBoxControl` wrapping keeps even a long filename
  without whitespace visible.
- Modal buttons capture their final OK/Cancel captions before sizing and use fixed measured
  two-dimensional bounds, avoiding AntdUI's later width-only re-shave.
- Ribbon, Settings, Parts List, alias, modal, and Workspace Parts header buttons share explicit
  normal, hover, pressed, toggled, disabled, and re-enabled state colors. Enabled captions target
  at least 4.5:1 contrast and disabled captions target at least 3:1.

## Regression evidence

### Focused presentation and geometry screens

- Consolidated camera/render/status/button/theme Release slice: **232/232 passed**.
- Protected local-fixture geometry/render/help slice: **158/158 passed**. This covered fallback
  overlays, hole face planes, non-plate through holes, validated solids, unified I/U/L profiles,
  markings, text orientation, geometry, Help, and export-facing fixtures.
- Footer/button/header follow-up after independent review: **49/49 passed**, including an
  AutoSize host row, long unbroken stage text, and Workspace Parts shared state styling.

### Full Release gate

`artifacts/validation/20260816-132628-201-p34872-d85f3eac/summary.json` records the final clean
gate. Its SHA-256 is
`5ad23ce2bb80f509ad400a3fa054af94a1e25953a44027719e9d13ba8ea40319`:

- pinned user-local .NET SDK 8.0.422 resolution: passed;
- locked restore and NuGet audit: passed;
- warning-as-error Release build: passed with zero warnings and zero errors;
- full suite including local NC1 fixtures: **1,109/1,109 passed**;
- executable launch: remained healthy for five seconds and was terminated intentionally by the
  harness; and
- `git diff --check`: passed.

An earlier retained run,
`artifacts/validation/20260816-132246-303-p36368-e60c936e`, correctly stopped on four new test
assertions: two expected the Workspace Parts header's established soft border after it joined the
shared state-color helper, and two compared reference normals receiving nearly equal light. The
header retained its soft border while sharing interaction colors, and the numerical shader test
was corrected to compare distinct stock/wall/bevel orientations. The direct **49/49** rerun and
the complete **1,109/1,109** gate then passed. This failed-first artifact is retained as process
evidence rather than hidden.

## Manual confirmation requested

Automated tests cannot prove target-driver rasterization or native AntdUI modal layout. Before the
next milestone push:

1. Inspect an I-beam, U-channel, angle, hollow section, through hole, and countersink at fitted,
   middle, and close zoom in all four surface modes with Overlays on and off.
2. In Light theme confirm pink visible/green hidden lines; in Dark confirm yellow visible/blue
   hidden lines. Repeat with Theme and Dark Blue viewport backgrounds, then spot-check Light Gray
   and White backgrounds. Translucent Blue must remain blue.
3. Confirm cut walls, bore walls, countersink shoulders/cones, and bevels with differing normals
   read clearly in every surface mode.
4. At 8 pt/18 pt, Compact/Comfortable, and preferably 100%/150%/200% scaling, narrow and widen the
   main window during processing. Confirm the full lifecycle, stage, `Working`, and percentage
   remain visible.
5. Open Clear All and other confirmations. Exercise normal, hover, pressed, disabled, and
   re-enabled buttons in Light and Dark; complete captions must remain inside their controls and
   readable in every state.
