# ADR-0005: Orthogonal render modes, contours, and markings

- Status: Accepted for public beta
- Date: 2026-08-05

## Context

DSTVER accidentally coupled the **Overlays** command to the translucent/X-ray surface mode.
Turning Overlays on replaced the selected solid surface style; cycling Render Mode implicitly
turned Overlays off. The same condition also hid geometry and text markings. This made a valid
processed part appear to lose holes and other fabrication information when only its presentation
style had changed.

The viewport has three different presentation responsibilities and they must not share one state
switch:

1. the triangle surface material;
2. inspection contours for the stock boundary and physical or semantic features; and
3. fabrication markings, including geometry markings and stroked text.

## Decision

The viewport owns two orthogonal user-controlled states:

- **Render Mode** selects exactly one surface presentation: Translucent Blue, Light Grey,
  Colored Faces, or Metal Material.
- **Overlays** independently shows or hides inspection contours. The enabled presentation uses
  the established yellow visible contours and blue hidden/X-ray contour shadows.

Geometry markings and text markings are an invariant inspection layer. They are drawn in every
render mode whether Overlays is on or off. Overlays never owns their visibility.

Overlay visibility does not promote semantic fallback evidence into physical geometry. A part
whose lifecycle diagnostics disclose nominal stock plus bounded feature rings will lose those
rings when Overlays is off; implementing the corresponding Boolean feature remains a separate
geometry/certification change.

Changing either presentation state must not rebuild or replace geometry, change the selected
part, move the camera, invalidate a processed result, mutate the processing queue, or alter the
other presentation state. A render-mode cycle preserves the Overlay value; an Overlay toggle
preserves the render mode.

The persisted setting stores the surface mode and Overlay value separately. Settings written by
the older combined model are migrated deterministically, preserving the closest surface style
and treating a saved legacy X-ray view as Translucent Blue with Overlays enabled. Invalid values
fall back to the documented default and emit the existing settings-normalization diagnostic.

## State matrix

Every cell below is supported. Geometry and text markings remain visible in all eight cells.

| Surface mode | Overlays off | Overlays on |
| --- | --- | --- |
| Translucent Blue | translucent blue triangles | translucent triangles plus yellow visible and blue hidden contours |
| Light Grey | neutral light-grey triangles | light-grey triangles plus yellow visible and blue hidden contours |
| Colored Faces | orientation-colored triangles | colored triangles plus yellow visible and blue hidden contours |
| Metal Material | metal-like shaded triangles | metal-like triangles plus yellow visible and blue hidden contours |

## Validation contract

Automated regression tests must lock:

- the four-mode cycle and command shortcuts;
- independent state changes in both directions;
- persisted-state normalization and migration;
- contour passes being gated only by Overlays;
- geometry/text marking passes being gated only by selected-geometry availability; and
- render changes having no geometry-processing or selection side effects.

The manual release matrix must exercise all eight cells on at least one part containing an outer
profile, holes, a geometry marking, and asymmetric text. It must also switch modes while
Overlays is on and off, orbit to visible and hidden faces, and confirm that the part and camera
do not jump.

## Consequences

The Render Mode and Overlays buttons now have narrow, predictable meanings. Feature disclosure
no longer disappears as a side effect of changing surface material, and a preferred translucent
or solid style can be used with or without contour inspection. Adding a future surface material
does not require another contour or marking implementation.

Wireframe and the former diagnostic band presets are not public render modes under this
contract. Developer-only diagnostics, if reintroduced, must use a separate explicitly labeled
surface and cannot overload the Overlays command.
