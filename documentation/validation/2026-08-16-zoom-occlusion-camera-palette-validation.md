# Zoom-stable overlay, camera smoothing, and palette validation

- Date: 2026-08-16
- Configuration: Release
- Outcome: automated gate passed; target-GPU visual confirmation remains
- Scope: viewport depth classification, camera input presentation, and theme-aware contour colors

> Historical checkpoint: the zoom/occlusion and camera results in this record remain current.
> Follow-up operator feedback replaced its same-hue hidden-contour palette and expanded surface/UI
> polish later the same day. The final contract and gate are recorded in
> [`2026-08-16-render-ui-polish-validation.md`](2026-08-16-render-ui-polish-validation.md).

## Reported behavior

Two views of the same hollow-section part showed correct hidden-line dimming at one camera
distance, followed by rear contours and markings becoming fully front-bright after a small zoom
step. Orbit and wheel input also appeared in visible event-sized stages. In Light theme, the blue
contour palette did not provide a clear inspection highlight.

## Root cause

The line shader applied a fixed clip-space pull-forward to contours and markings, and the bright
pass accepted equal depth. At approximately `distance = 1.5 * scene radius`, the former spherical
clip calculation moved the near plane from a useful positive depth to its minimum floor. That
reduced depth precision by several orders of magnitude in one ordinary wheel notch. The constant
line bias then became larger than the real depth separation across a thin wall, so a rear line
could pass the bright visible test.

A representative 2,000 mm long bound reproduced the discontinuity. Across one normal zoom notch,
an 8 mm rear-line separation fell from approximately `1.405e-4` to `1.14e-7` window-depth units,
while the old contour pull-forward remained approximately `5e-6` window-depth units.

This was a camera/projection and GL-state fault. The NC1 parser, validated-solid builder,
prepared geometry buffers, processing cache, countersink construction, and export mesh were not
changed in this pass.

## Implemented contract

1. Near/far planes now enclose the camera-forward projection of the actual scene AABB with a
   conservative tolerance. Long, narrow members no longer inherit the much larger spherical depth
   range when their projected depth is small.
2. Contour and marking passes use no clip-space pull-forward. Their opaque visible pass uses
   strict depth testing; the existing filled-surface polygon offset provides coplanar separation.
   Hidden diagnostic passes remain depth-independent and do not write depth.
3. Raw left-drag orbit and wheel input enter a pure bounded accumulator. A 16 ms UI timer consumes
   a 35 ms exponential response and drains the exact remainder within a 140 ms tail. This creates
   intermediate frames without momentum, coasting, or post-input drift.
4. Orbit deltas are converted from device pixels to logical pixels before sensitivity is applied.
   Reset, face snap, pan, resize, geometry fit/rebind, settings entry, and shutdown cancel pending
   interpolated motion before applying their explicit state.
5. Light-theme visible and hidden contours use high-contrast bright pink, with the hidden pass
   subordinate through alpha and width. Dark theme retains the established yellow visible edge and
   uses equally bright pink for hidden/X-ray evidence.
6. Translucent Blue now owns an independent palette value. Changing hidden contours to pink cannot
   recolor the surface material.

## Regression evidence

### Focused camera and renderer contracts

The final focused Release run passed **98/98** tests covering:

- projected-AABB containment and the former `1.5R` precision threshold;
- exact zoom and orbit conservation through bounded smoothing;
- finite/pole-safe navigation, DPI-normalized input, reset, face snap, and context commands;
- unbiased strict contour/marking depth state;
- pink contour dominance, composited contrast, and independent blue translucent surfaces.

### Geometry and overlay preservation

The high-risk local-fixture Release slice passed **186/186** tests. It included fallback-overlay,
hole-face-plane, non-plate through-hole, countersink/validated-solid, I/U/L/open-profile,
marking-domain, text-orientation, geometry, camera, and Help coverage. This is the regression gate
protecting the two-year geometry correction and the later fallback-overlay cleanup.

### Full Release gate

`artifacts/validation/20260816-101932-612-p35220-847b5b9e/summary.json` records a
clean finished-source gate. Its SHA-256 is
`ab7e14df82402b03c4ecdd9de1a12ef8e52fccb383082724781dca9d106fbd76`:

- SDK resolution: passed with the pinned user-local .NET 8.0.422 host;
- locked restore and NuGet audit: passed;
- Release build: passed with zero warnings and zero errors;
- complete test suite, including local NC1 fixtures: **1,078/1,078 passed**;
- executable launch: remained healthy for the five-second smoke interval and was then terminated
  intentionally by the harness;
- `git diff --check`: passed.

## Manual target-GPU confirmation

Automated tests validate the projection math, state policy, palettes, real fixture geometry, and
executable lifecycle, but this repository does not contain a framebuffer golden-image harness.
Before publishing, use the same hollow-section part from the report and confirm:

1. At fitted, middle, and nearest useful zoom, rear edges and rear markings remain subordinate;
   only geometrically unoccluded lines receive the visible style.
2. Repeat on one I-beam, U-channel, and angle fixture, including a countersink-bearing part.
3. Short and continuous left drags and wheel bursts settle smoothly with no movement after the
   short drain interval; Reset View and face snaps stop any pending motion immediately.
4. Light theme shows bright pink contours. Dark theme shows yellow visible edges and pink hidden
   evidence. Translucent Blue stays blue in both themes.
