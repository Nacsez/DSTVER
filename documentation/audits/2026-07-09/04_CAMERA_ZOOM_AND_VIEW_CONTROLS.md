# Camera, zoom, and view-control remediation

## Confirmed defects

### Zoom is fixed-scale and nonlinear in the wrong way

Relevant code:

- `UI/Forms/MainForm.State.cs:34-40`
- `UI/Forms/MainForm.Rendering.cs:447-477`

The camera uses fixed values of approximately 10 minimum, 500 default, and 10,000 maximum. Wheel input is reduced to its sign, so a high-resolution wheel/trackpad delta loses magnitude. The step is a cubic function of camera distance and is capped at 35% of the current distance. It is modest around the default but reaches roughly one-third of the distance per notch for larger parts, which is perceived as a jump.

Bundled fixture lengths span at least about 63.5 mm to 9740.9 mm. One fixed range/default cannot frame these parts consistently.

### Fit, reset, and orientation are not bounds-aware

File load does not calculate a camera fit. Reset and orientation-cube selection force distance 500 and target origin. They can make a small part tiny, clip a large part, or lose an off-origin geometry target. A camera-only reset also marks geometry dirty and triggers unnecessary rebuild work.

### Projection clipping is fixed

`MainForm.Rendering.cs:101-107` uses fixed near/far values of 1 and 10,000. Large parts and distance extremes can intersect the near/far planes, while a very broad fixed ratio also wastes depth precision.

### Pan has two inconsistent implementations

- Right-drag unprojects against the near plane; its world scale does not track the target depth/camera distance correctly.
- Middle-drag multiplies pixel deltas by 1,000 and applies a clip-space vertex-shader offset. This is separate from the camera target and can jump dramatically or disagree with reset/orientation behavior.

There should be one world-space pan model whose sensitivity naturally follows camera distance and viewport size.

### Orientation cube picking is not reliable

Relevant code:

- `Core/Rendering/RenderCube.cs:15-22`, `134-189`
- `MainForm.Rendering.cs:241-245`, `431-445`, `532-540`

The cube is drawn with dynamic size/margins but hit-tested with fixed values. Picking tests an unrotated axis-aligned cube from a ray whose construction can favor the back face across the hit rectangle, so visible faces are not reliably distinguishable. Mouse-up inside the cube can snap after an orbit drag even if the press did not begin as a cube click.

Top/bottom snaps use pitch ±90°, while `LookAt` always uses world `UnitY`. At the pole this makes the forward and up vectors parallel/antiparallel and produces a singular basis. The initial 45°/30° oblique view can also be labeled “Front” by broad status rules, which misrepresents screenshot/view context.

## Target camera state

Use one coherent camera model:

```text
CameraState
  TargetWorld
  Orientation (quaternion or yaw/pitch with pole-safe up handling)
  Distance
  Projection { VerticalFov, Aspect, Near, Far }
  SceneBounds / SceneRadius
```

Remove independent clip-space drag offset from normal navigation. Orbit changes orientation, zoom changes distance, and pan changes `TargetWorld`. Reset/fit and cube snaps operate on the same state.

## Bounds calculation

After a successful geometry build, calculate finite bounds from the authoritative display/canonical geometry:

- center `C = (min + max) / 2`;
- half extents `E = (max - min) / 2`;
- bounding sphere radius `R = length(E)`, with a documented nonzero fallback for degenerate/empty previews.

Use bounds after manufacturing features are applied, but keep the stock/profile bounds available if users need a stable fit unaffected by markings. Do not include HUD, orientation cube, or screen-space overlays.

## Fit-to-view formula

For a perspective camera, account for both vertical and horizontal FOV:

```text
halfV = verticalFov / 2
halfH = atan(tan(halfV) * aspect)
limitingHalfFov = min(halfV, halfH)
dFit = margin * R / sin(limitingHalfFov)
```

Use a margin around 1.10–1.20 as a product setting, then validate portrait and landscape windows. A tighter oriented-bounds calculation can project all eight bounding-box corners along the selected view and solve the required distance; the sphere formula is a safe initial implementation.

On import:

- set target to `C`;
- retain the chosen default orientation;
- set distance to `dFit`;
- calculate dynamic clipping;
- clear obsolete pan offsets.

Reset should perform the same fit. Orientation cube actions should change orientation and either preserve the current distance/target or invoke a clearly named “orient and fit” behavior. Do not silently combine both semantics.

## Smooth scale-independent zoom

Use the full wheel delta and multiplicative/exponential distance scaling:

```text
notches = wheelDelta / 120.0
targetDistance = distance * exp(-zoomRate * notches)
```

A starting `zoomRate` of about 0.10–0.16 gives roughly 10–15% change per conventional notch. Tune with mouse wheels and high-resolution touchpads. The formula produces similar perceived sensitivity for a 64 mm plate and a 10 m member.

Optional smoothing may interpolate current distance toward target distance over roughly 80–120 ms. It must not add latency to discrete commands or make a CAD inspection view drift after input ends. Cancel/settle deterministically before fit/reset.

Respect system conventions for wheel direction and modifiers. If adding “zoom to cursor,” raycast the part or use the target plane and update `TargetWorld` so the point under the cursor remains stable. Do not implement it as a screen translation.

## Dynamic limits

Derive navigation bounds from scene scale, not global magic constants. A reasonable policy to validate is:

```text
minDistance = max(10 * geometryTolerance, 0.002 * R)
maxDistance = max(100 * dFit, 100 * R)
```

The exact coefficients are UX choices, but tests should assert behavior in ratios to `R`/`dFit`. Prevent crossing through the target unless an explicit first-person mode exists.

For orthographic mode, use the same exponential rule on orthographic height and derive limits from bounds.

## Dynamic clip planes

Recompute near/far as the camera changes. For example, based on distance `d`, radius `R`, and a safety margin:

```text
near = max(minNear, d - clipMargin * R)
far  = max(near * minimumRatio, d + clipMargin * R)
```

Use a small `minNear` derived from scene/geometry tolerance and make `clipMargin` large enough for rotations and off-center bounds. Validate camera-inside-bounds behavior separately. A reverse-Z/depth-buffer upgrade may improve extreme scale ranges, but dynamic planes are required first.

## Correct world-space pan

At the target depth, one viewport pixel corresponds approximately to:

```text
worldPerPixel = 2 * distance * tan(verticalFov / 2) / viewportHeight
```

For pixel delta `(dx, dy)`:

```text
target += (-dx * worldPerPixel) * cameraRight
target += ( dy * worldPerPixel) * cameraUp
```

Use pole-safe camera axes. The same logic can support right or middle drag according to the chosen input map, but there should be only one pan state. Remove the `* 1000` clip-space path.

## Pole-safe orientations

Prefer a quaternion orientation or construct an alternate up vector when view direction is nearly parallel to world Y. For canonical top/bottom views, choose a stable screen-up direction such as world Z or the part length axis. Define and test exact front/back/left/right/top/bottom camera bases rather than approximating them with yaw/pitch quadrant labels.

The view-status label must be exact:

- show a named canonical face only within a small angular tolerance;
- otherwise show `Perspective`/`Custom` and optionally yaw/pitch;
- include enough state in screenshots to avoid falsely labeling an oblique view as Front.

## Orientation cube interaction

- Use the actual rendered cube viewport rectangle for hit-testing.
- Transform the pick ray by the inverse cube view rotation or render an ID-picking buffer.
- Require mouse-down and mouse-up inside the same target with a click-motion threshold.
- Do not fire after an orbit drag.
- Add keyboard-accessible canonical view commands independent of the cube.
- Test all six faces after arbitrary orbit, resizing, high DPI, and non-default cube size/margins.

## Camera test plan

| Test | Pass condition |
|---|---|
| Bounds fit at 63.5, 500, 2000, and 9740.9 mm | All eight bounds corners visible with configured margin |
| Wide/tall/square viewport | No horizontal or vertical crop |
| Wheel equivalence | Equal notch totals produce equal final distance regardless of event chunking |
| Scale independence | Per-notch distance ratio is constant across part sizes |
| High-resolution delta | Partial deltas accumulate smoothly; sign-only behavior is absent |
| Min/max | Limits scale with scene; no target crossing or runaway float values |
| Clipping | Whole part remains within near/far through fit, orbit, pan, and allowed zoom range |
| Reset | Restores documented orientation/target/fit without rebuilding geometry |
| Pan | Same pixel motion produces correct world-per-pixel scaling at multiple distances |
| Cube | Each visible face snaps to its exact canonical basis at multiple DPI/window sizes |
| Cube click semantics | Drag ending over cube does not snap |
| Top/bottom | View matrix is finite and stable; no singular `LookAt` |
| Labels | Only exact canonical views receive face names |

Add pure unit tests for formulas and state transitions, plus a small UI/input harness for wheel, resize, DPI, and cube picking. Camera behavior should not require an active OpenGL context to test its mathematics.

## Completion gate

- Import and reset frame every valid part from the smallest to largest fixtures.
- Zoom is proportional, uses full input delta, and has no large-distance jumps.
- Limits and clip planes are bounds-aware.
- Pan/orbit/zoom share one world-space camera state.
- Top/bottom orientations are pole-safe.
- The cube reliably selects all six faces and cannot snap after an unrelated drag.
- Camera-only actions do not rebuild geometry.
