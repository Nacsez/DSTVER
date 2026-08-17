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
2. inspection contours for stock and feature boundaries present in the displayed solid; and
3. fabrication markings, including geometry markings and stroked text.

## Decision

The viewport owns two orthogonal user-controlled states:

- **Render Mode** selects exactly one surface presentation: Translucent Blue, Light Grey,
  Colored Faces, or Metal Material.
- **Overlays** independently shows or hides inspection contours. Light theme uses bright pink
  visible contours and muted green hidden/X-ray evidence; Dark theme keeps yellow visible
  physical edges and uses muted blue hidden/X-ray evidence.

Hidden/visible status comes from geometry and depth, not a color or zoom heuristic. The visible
contour pass uses an unbiased strict depth comparison. Dynamic near/far planes enclose the
camera-projected scene AABB with a bounded tolerance instead of switching precision according to
the scene's enclosing sphere. This preserves the same classification while orbiting and across
the supported zoom range.

The translucent surface color is a separate palette role. **Translucent Blue** remains blue in
both themes and cannot inherit the hidden-contour color merely because both roles once shared a
backing value.

All surface modes use the same inexpensive two-sided key/fill normal evaluation. Light Grey,
Colored Faces, and Translucent Blue apply a shared bounded form tone; Metal Material retains a
stronger diffuse response and small view-dependent highlight. This makes interior walls, cut
faces, countersinks, and bevels with differing normals legible without adding textures, shadow
maps, semantic face tags, or another render pass. Coplanar prepared faces retain physical-depth
and boundary cues; the renderer does not invent an inner-face classification.

Geometry markings and text markings are an invariant inspection layer. They are drawn in every
render mode whether Overlays is on or off. Overlays never owns their visibility.

The normal overlay is a view of physical topology, not a second source-intent preview. A `BO`
entry/exit ring may be drawn only when its through opening survived into the displayed solid;
an applied `AK` or `IK` internal boundary must likewise be discoverable in the overlay. Rejected,
unsupported, or no-effect `BO`/`AK`/`IK`/`SC` rows stay available in the DSTV inspector,
source-linked diagnostics, operation disclosure, and logs instead of being drawn as rings or
paths.

Geometry processing preserves two mesh roles to enforce that rule. The stable pre-feature
`ProfileBoundarySourceMesh` supports stock validation and dimensional comparisons. The
topology-faithful `FeatureEdgeSourceMesh` supplies the renderer's physical feature edges and
contains only geometry that survived into the displayed solid. In particular, successful
integrated I-section internal cuts derive their overlay boundaries from final topology rather
than the pre-feature stock snapshot.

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
| Translucent Blue | translucent blue triangles | translucent blue triangles plus theme-aware contours |
| Light Grey | neutral light-grey triangles | light-grey triangles plus theme-aware contours |
| Colored Faces | orientation-colored triangles | colored triangles plus theme-aware contours |
| Metal Material | metal-like shaded triangles | metal-like triangles plus theme-aware contours |

The theme-aware contour palette is:

| Application theme | Visible physical contour | Hidden/X-ray contour |
| --- | --- | --- |
| Light | high-contrast bright pink | muted green, visually subordinate |
| Dark | established bright yellow | muted blue, visually subordinate |

## Validation contract

Automated regression tests must lock:

- the four-mode cycle and command shortcuts;
- independent state changes in both directions;
- persisted-state normalization and migration;
- contour passes being gated only by Overlays;
- normal contours being a subset of displayed-solid topology, with no unapplied `BO` rings or
  `AK`/`IK`/`SC` paths and no missing boundary for a successfully integrated internal cut;
- separate stock-boundary and final-topology feature-edge mesh roles;
- stable visible/hidden classification while zooming and orbiting, including long members whose
  bounding sphere is much deeper than their camera-projected AABB;
- unbiased strict depth testing and projected-AABB clip-plane containment;
- theme-specific contour contrast and a separately owned blue translucent-surface color;
- geometry/text marking passes being gated only by selected-geometry availability; and
- render changes having no geometry-processing or selection side effects.

The manual release matrix must exercise all eight cells on at least one part containing an outer
profile, holes, a geometry marking, and asymmetric text. It must also switch modes while
Overlays is on and off, orbit to visible and hidden faces, and confirm that the part and camera
do not jump. Repeat the hidden-face check at several zoom values in Light and Dark themes; rear
contours must never switch into the visible color merely because the camera moved closer.

## Consequences

The Render Mode and Overlays buttons now have narrow, predictable meanings. Feature disclosure
no longer disappears as a side effect of changing surface material, and a preferred translucent
or solid style can be used with or without contour inspection. Adding a future surface material
does not require another contour or marking implementation.

The physical overlay no longer doubles as fallback source disclosure. That evidence remains
available through source inspection, diagnostics, operation accounting, and logs without making
an uncut solid appear to contain a hole or hiding a physically applied internal boundary.

Contour and translucent-surface colors are intentionally separate palette roles. Future palette
changes must preserve that separation and must validate composited contrast, rather than reusing
one value for unrelated render passes.

Wireframe and the former diagnostic band presets are not public render modes under this
contract. Developer-only diagnostics, if reintroduced, must use a separate explicitly labeled
surface and cannot overload the Overlays command.
