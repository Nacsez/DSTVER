# Changelog

Notable changes are recorded here. The project follows semantic versioning once releases are
published; audit-integration commits do not by themselves constitute a release.

`Unreleased` can include changes exercised in numbered internal development/test installers.
Those packages are not project releases unless a dated release section and publication record
are added under `RELEASE_POLICY.md`.

## Unreleased

### Release preparation

- Shorten STL and faceted STEP confirmations and results. Keep omissions and skipped
  parts visible. Open **Details** to copy a full report or review individual batch results.
- Restore the full 3D workspace after minimizing and reopening the window.
- Turn F1 Help into a searchable offline manual for opening, inspecting, organizing
  and sharing parts. Explain the source block codes and recovery steps in plain language.
- Align the proposed 1.0.0 Windows x64 installer, portable package and build workflow
  on SDK 10.0.405 with the self-contained .NET 10.0.16 runtime.

### Viewer and workflow

- Cut AK outer boundaries and IK openings into the displayed section, including angle legs, channel and tee walls, rectangular and developed round sections, and explicitly dimensioned custom sections. STL and faceted STEP preserve the processed cuts. An NC1 contour coordinate selects its physical point or incoming edge.
- Correct the round profile mapping to RU solid bar and RO tube. An unpaired interior loop on a solid bar reports its source line when its exit or depth is unknown.
- Select NC1 rows to inspect displayed bores, slots, contour segments, cuts and markings. Frame or clear a selection from the inspector. Saved pictures can explicitly include the outline.
- Unified import extensions and saved import paths. Improved folder aliases, library sizing, import feedback, lifecycle labels, diagnostics, theme contrast and keyboard behavior in Settings.
- Made model-export counts consistent between single and batch workflows. Added disclosure of the final filename suffix and a compact receipt with technical details.

### Platform and exchange

- Moved Windows Forms and offline packages to .NET 10 LTS. The viewport requests OpenGL 4.6 Core
  with a 3.3 Core fallback. Opt-in diagnostics record the driver, runtime and first rendered frame.
- Updated AntdUI, native GLFW and test dependencies, refreshed locked packages and CI action pins,
  pinned the portable Inno Setup compiler by SHA-256, and added a package gate for the bundled
  desktop and core runtime servicing versions.
- Adopted the processed visual model as the long-term fidelity target for display, STL and faceted
  STEP. Manufacturing-grade outputs and machine control are outside product scope.

### Added

- Parts List is now a separate, modeless taskbar window with the DSTVER logo and standard
  minimize/maximize controls. It remains open after imports so the main workspace stays
  interactive; choosing **Parts List** again restores a minimized window maximized or brings the
  existing window forward. Settings retains modal priority while it is open.
- Parts List now supports persisted, named folder aliases through a compact right-aligned
  **Use Alias** checkbox, alias dropdown, **+**, and **-** controls. The dropdown selects an
  alias, the checkbox switches between it and the unchanged default Parts Path, and removing an
  alias requires confirmation and never deletes its folder or source files. A Parts List loading
  bar provides visible feedback while initial or refreshed folders are being populated.
- Workspace Parts now offers compact **Group By**, **Sort By**, and
  **Ascending/Descending** controls. One DSTV header property can form expandable groups while
  parts sort by filename or selected text/numeric metadata; the defaults are no grouping and
  Filename descending. Choices persist with the workspace layout, a red X clears grouping, and
  the default-off **Sort Group By Fields** option lets sort direction also reverse group headers.
  Group headers never become display or action targets, and existing selection gestures,
  context commands, and lifecycle glyphs remain intact.
- Workspace Parts now separates the displayed part from a Ctrl/Shift/Ctrl-drag action group.
  Remove Part, Reprocess, STL, and STEP share that group across ribbon and context-menu routes;
  retained-payload batch exports choose one folder, preserve the viewport selection, preflight
  each mesh, and allocate non-colliding beta-disclosure filenames.
- Compact scalable Workspace Parts status glyphs replace appended lifecycle labels: grey outline
  for not processed, yellow circle for processing, green square for processed, and an orange
  warning triangle for a retained blocker. A single blocked part can open a responsive,
  source-linked View Blockers explanation with effect and remediation.

- A command-bar **Faces** dropdown between Reset View and Render Mode exposes Top, Bottom,
  Left, Right, Front, and Back through the same command route as the viewport right-click menu,
  preserving the current target and zoom. Its measured small downward caret replaces the
  overlapping right-arrow treatment at every icon/font/density combination.
- Compact checked workspace utilities beside Help hide and restore the full-height Workspace
  Parts pane and Header Info/DSTV inspector. Reviewed mirrored arrows remain visible in
  None/Small/Large icon modes, with no ambiguous L/R caption fallback. Visibility and useful
  expanded widths persist through DPI-aware workspace-layout restores.
- An opt-in Directional Arrows orientation widget for all six X/Y/Z directions, with the
  established clickable Classic cube retained as the default, a persisted 1-5 size setting
  whose level 3 preserves the former size, and an independent optional nearest-face HUD line.
- Independent default STL and STEP export folders, Workspace Parts Up/Down navigation and a
  session-only right-click **Remove Part** action, plus a drag-aware viewport context menu with
  Remove Part, Top/Bottom/Left/Right/Front/Back face navigation, and Reset View.
- A Settings Export tab with a true dropdown for persisted PNG/JPEG/BMP screenshot types and
  editable preset-backed naming masks for screenshots, STL, and shared STEP/STP names. Custom
  prefixes, suffixes, separators, source/date/time tokens, and any NC1 header field round-trip;
  invalid masks stay visible for correction, and required beta suffixes remain outside the mask.
- A keyed, selection-independent multi-part work queue with per-loaded-part result retention,
  revision-safe publication, prompt foreground nominal previews, and completed/total footer
  progress for opt-in pre-render batches.
- Responsive layout regression coverage across every supported 8-18 pt font, Compact and
  Comfortable density, and representative 100%, 150%, and 200% DPI metrics.
- A persisted command-icon display setting with None, Small (approximately two-thirds of text
  height), and Large (approximately one-and-a-half times text height) options, plus a live
  settings preview and DPI/font-relative layout sizing.
- A real tooltip and accessible description for the retained multi-file pre-render option,
  explaining sequential background processing, faster later selections, and batch/cache costs,
  now accompanied by a visible information glyph.
- Exact PNG asset hashes/dimension regression coverage and documented asset provenance.
- Apache-2.0 project metadata, `NOTICE`, and a release-time legal payload that bundles and
  hashes applicable dependency and self-contained-runtime license notices.
- Clone-local agent/contributor guidance, a normative product/UI design contract, a concise
  current-status page, an explicit DSTV source policy, and a regression-oriented pull request
  template. The July audit set is now clearly archived rather than advertised as live policy.
- A beginner-first pass over the bundled offline Help, with task outcomes, prerequisites,
  ordered steps, expected results, recovery guidance, plain-language definitions, and novice
  search vocabulary.

- Immutable SHA-256 source snapshots, structured diagnostics/lifecycle state, and operation
  accounting.
- Lossless DSTV lexer/parser modes, named dialect attribution, typed hole/contour semantics,
  and fail-closed unresolved-operation handling.
- Immutable double-precision topology, tolerance context, validation, canonical B reference
  engine, deterministic geometry/cache identity, and owned semantic presentation edges.
- Conservative capability registry and persistent document status presentation.
- Central export preflight, deterministic ASCII/binary STL candidate serialization, internal
  read-back, cancellation/progress, atomic replacement, and reports/hashes.
- Bounds-aware camera controller/integration with projected-AABB clip planes, DPI-aware cube and
  orbit interaction, atomic versioned settings, and cancellable generation/cache foundations.
- Responsive safe-preview policy, explicit reload/reprocess command, per-node processing labels,
  orthogonal surface/contour presentation controls, and capability-registry-generated help table.
- Topology-gated Validated STL (Beta) and shading-capable Faceted STEP (Beta) display and
  visualization output with immutable mesh capture, deterministic serialization, atomic
  replacement, hashes, and role/unit metadata. Legacy preview/wire serializers remain
  internal compatibility paths.
- Validated STL now carries a compact ASCII `DISPLAY_MODEL_APPROX_UNITS_MM`
  marker in the serialized solid name, while export reports reconcile canonical-applied,
  preview-applied/partial, and unapplied/unresolved source-operation categories.
- Coherent nominal profile solids, deterministic BSP mesh Boolean operations, bounded numerical
  sliver repair, and closed-manifold topology reports for release preview and exchange
  validation.
- Pinned SDK/dependency locks, bounded validation runner, hardened CI, QA documentation, and
  architecture decision records.
- A responsive geometry-presentation pipeline: coherent nominal profiles appear immediately,
  detailed topology builds in a cancellable single background lane, an indeterminate status
  progress bar remains live, stale generations cannot publish, and completed results are reused
  from a full-SHA/options/version keyed bounded session cache.
- Theme-aware manufacturing viewport palettes, lightweight inspection/face-orientation shaders,
  separate semantic/geometry-marking/text-marking line layers, and one-time OpenGL capability
  diagnostics.

### Changed

- Multi-file Open, drag/drop, and Parts List imports now cache immutable DSTV header metadata and
  rebuild the grouped/sorted Workspace Parts presentation once per completed batch instead of
  reparsing and rebuilding every loaded row after every file. This removes quadratic UI-thread
  presentation work without changing source snapshots, processing order, selection, or geometry.
- Opt-in diagnostic logging now records Parts List folder-load generations, worker completion,
  stale-result suppression, UI publication, cancellation, and exact I/O failures so asynchronous
  scan problems can be reconstructed without relying on screenshots or manual error capture.
- The active contributor direction now treats stale branches, old screenshots, and dated audits as
  historical evidence rather than a current UI specification. Protected surfaces are refined
  incrementally against the checked-in design contract and regression suite instead of being
  replaced wholesale.
- Workspace Parts action groups now survive native mouse-up, focus, and command-dispatch
  transitions, so Ctrl/Shift selections remain available to ribbon and context-menu operations.
  User-facing orange warnings are limited to failures that prevent usable display geometry or
  source features genuinely absent from the final presentation; detailed diagnostic and export
  accounting remains available without nagging normal visual-reference workflows.
- Workspace Parts removal now abandons every selected part's active pre-render ledger entries
  before cancelling its keyed work. Partial removal immediately corrects the footer denominator,
  removing the final tracked part hides progress, and late cancellation cannot become a false
  processing failure.
- The former Interaction and Workspace Settings tabs are one focused **Options** tab. It retains
  reverse zoom, DSTV line numbers, background pre-rendering, and a new default-on viewport-legend
  toggle while removing the vestigial compact-command, status-hint, and reset-layout controls.
  Scrolling anywhere in Settings now moves the current page without changing hovered dropdowns;
  precision-wheel input is accumulated correctly, including over an open dropdown. Settings are
  persisted from an isolated candidate so a failed save cannot leak partial changes into the
  live workspace. Ribbon density follows the main density choice and footer hints remain
  consistently visible.

- Workspace Parts now uses the complete left-pane height. The timestamp-only Import Queue and
  redundant inspector Export tab were removed without changing background processing, retained
  geometry, footer progress, ribbon export commands, or Settings Export preferences.
- The DSTV inspector now dedicates its tab to the ordered source-line table; its redundant
  Search/filter header and Line Information panel were removed. An English AntdUI localization
  provider is installed before any forms are created, so its built-in edit menus no longer
  appear in Chinese.
- Clear All now asks for themed confirmation before changing the session, states that source
  files remain on disk, and immediately repaints Workspace Parts empty after confirmation.
- Settings retains a normal sizable Windows frame and resize grip while keeping every tab
  scrollable at constrained sizes for every supported font, density, and DPI. Its default client
  area is now 50% larger in both dimensions, while the existing working-area clamp still keeps it
  usable on smaller displays. The nearest-face value now has a dedicated measured HUD line instead
  of being clipped inside the main view line.
- Final STL, STEP, and STP destinations are normalized after the Save dialog returns, so manual
  filename edits cannot remove the required `.validated-beta.stl`, `.faceted-beta.step`, or
  `.faceted-beta.stp` disclosure. If normalization redirects to an existing disclosed file,
  DSTVER requires a second explicit replacement confirmation before writing.
- Right-button drags that begin over viewport HUD or overlay controls now pan through the same
  camera path as drags on the render surface, while stationary presses still open the context
  menu. A Classic-cube press that crosses the DPI-aware click threshold promotes smoothly to
  orbit without applying the accumulated press distance as a camera jump.
- Orbit and wheel-zoom input now use short bounded smoothing instead of visible event-sized
  stages. Device-pixel orbit deltas normalize to logical pixels, the exact requested movement is
  conserved, and pending motion drains without inertia or post-input drift.
- Parts List Best Fit now clears AntdUI's stale manual-width override cache before recalculating
  columns and fails open with opt-in diagnostic evidence if that private compatibility seam
  changes. The DSTV inspector's designer font is converted through DPI-aware device units.
- Alerts, Parts List banners/footer/filters, the main status/progress area, Settings, Command
  Search, the DSTV inspector, export descriptions, and viewport HUD now derive their occupied
  sizes from measured text and wrap or scroll constrained content instead of clipping it.
- Main footer lifecycle, stage, and percentage content now reflow into measured rows at narrow
  widths, including long unbroken part names; indeterminate work says `Working`, and determined
  work exposes a complete integer percentage. Modal, ribbon, Settings, Parts List, alias, and
  Workspace Parts header buttons use final-caption bounds plus explicit normal/hover/pressed/
  disabled contrast so labels cannot be shaved or disappear during theme interactions. Popup
  and modal default buttons now receive that palette globally, so neutral actions such as Cancel
  remain readable on Light-theme hover instead of fading into the background.
- Ribbon buttons and separators are vertically centered as a complete icon/text block and can
  shrink again after a larger font pass; the dedicated compact-command-bar setting now affects
  ribbon metrics.
- Pre-render batches no longer drive tree selection or cancel work when the user navigates.
  Selecting a retained processed part binds it directly without an intermediate `PROCESSING`
  state, while Remove, Clear All, Reprocess, identity changes, and shutdown clean up their
  corresponding work.
- Command icons now keep a vertically centered icon/text block and retain their PNG in normal,
  hover, toggled, and disabled states; Reprocess uses the reviewed reset/refresh artwork.
- The AntdUI Parts List restores unmodified click-drag selection of contiguous rows while
  preserving Ctrl/Shift and keyboard selection behavior. Drag-range hit testing now uses the
  table's real content coordinate system and follows a stationary pointer while the table scrolls
  in either direction, without collapsing the committed range on mouse-up.
- Render Mode now cycles exactly four surface presentations—Translucent Blue, Light Grey,
  Colored Faces, and Metal Material—while Overlays independently toggles theme-aware
  stock/feature contours. Light theme uses bright pink visible edges and muted green hidden/X-ray
  evidence; Dark theme keeps yellow visible physical edges and muted blue hidden/X-ray evidence.
  Geometry and text markings remain visible in all eight combinations; persisted beta.4 render
  settings migrate deterministically. All four surface modes use inexpensive normal-based form
  shading so hole walls, cut faces, countersinks, and bevels remain readable.
- Appearance settings again offer black, white, gray, and blue viewport backgrounds independently
  of System/Light/Dark application chrome, with legacy color migration.
- Project-tree, HUD, status-bar, dialog, and help presentation now use the direct processing
  states `NOT PROCESSED`, `PROCESSING`, `PROCESSED`, and `PROCESSING ERROR`; detailed fidelity
  and source-operation evidence remain available separately for diagnostics and export gates.
- The modern command bar, overflow menu, inline export actions, and parts-folder control use the
  reviewed 64x64 light/dark DSTVER PNGs instead of the temporary embedded Fluent SVG subset.
- Project licensing changed from MIT to Apache-2.0 by maintainer decision; third-party
  components remain under their own listed terms.
- SI/Sn stroke text now derives readability from the handedness of its rotated face or
  reference-plane frame. Mirrored faces reflect only the glyph advance coordinate inside the
  existing bounds, so the selected surface, marking angle, vertical direction, and world-space
  bounding footprint do not move. Reference-plane normal alignment ignores perpendicular side
  walls near thin-stock edges before deciding the outward side.
- The bundled Help window again uses a grouped knowledge-base tree and article presentation
  instead of dashboard-style cards. Its new search page and index are fully local, ship with
  the self-contained application, and retain the current processing, appearance, Parts List,
  and beta-export guidance.

- Beta UI export accepts usable processed display geometry after topology preflight and
  identifies the result as a reasonable approximation for display and visualization.
- Export operation accounting now reconciles canonically applied, preview-applied/partial,
  and unapplied/unresolved source rows, so physical BO/AK/IK/SC geometry is no longer
  mislabeled as omitted while approximate application remains certification-blocking.
- Legacy geometry and adjacency-derived edges are restricted to preview paths.
- Normal interactive non-canonical viewing now uses coherent profile volumes and applies
  supported planar BO/AK/IK footprints physically, including face-specific I-section
  web/flange contours and through holes. The validated I-section path and both beta export
  routes enforce their documented closed-manifold gates; declared I-section root radii and
  AK/IK depth preparations remain source-linked beta approximations with explicit diagnostics.
- B-profile preview accounting records only individually committed AK/IK/BO/SC operations;
  secondary, unsupported, invalid, outside-domain, no-effect, and fallback operations stay
  blocked with source-line diagnostics.
- The translucent surface mode and contour overlay no longer depend on leaked GL state, share a
  palette role, or mutate one another. Translucent Blue remains blue while hidden contours retain
  a distinct subordinate style. Front-face KO marking coordinates share the positive face-local
  Y mapping used by hole placement.
- Validated non-plate fallback no longer merges unapplied AK/IK/SC source paths into the
  physical feature-edge overlay. This removes floating I/U contour diagonals, winding-sensitive
  channel bowties, and duplicated angle perimeters. Unapplied BO rings are now suppressed too:
  normal rings and feature paths are published only when their geometry survived into the
  displayed solid, while source-linked diagnostics and operation disclosure retain rejected
  intent without claiming that it is visible.
- Validated `I`, `U`, `M`, and supported `L` recovery now reapplies every individually resolvable through `BO`
  to a coherent nominal wall when the primary combined feature build is rejected. Accepted
  recovery remains printable, preserves independent entry/exit overlays, records only committed
  holes as applied, and reports a partial result instead of silently replacing physical holes
  with overlay rings. Angle recovery covers Front/vertical-leg and Bottom/horizontal-leg holes
  inside their paired material-wall domains. Other unsupported or unapplied work stays blocked;
  profile families without recovery retain the fail-closed fallback.
- Geometry results now preserve a stable pre-feature `ProfileBoundarySourceMesh` for validation
  and dimensional checks plus a topology-faithful `FeatureEdgeSourceMesh` for rendering. The
  latter carries successful integrated I-section internal-cut boundaries into the overlay, so
  the physical overlay cannot omit a feature that is already present in the displayed solid.
- Semantic contours, KO/PU geometry markings, and SI/Sn text markings now render in three
  distinct high-contrast colors. Visible contour and marking passes use unbiased strict depth
  testing, hidden diagnostic passes do not write depth, and camera clip planes follow the
  projected scene AABB. Rear contours therefore remain classified as hidden while zooming,
  including on long I, U, angle, and hollow-section members.
- The former position-radial Colorful shader is now the translation-invariant **Colored Faces**
  view. **Light Grey**, **Metal Material**, and **Translucent Blue** use inexpensive normal-based lighting
  without textures, shadows, or extra render
  targets.
- Directional BO overlays now anchor to the requested local material surface rather than an
  unrelated stock extremum. Compatible KO/PU construction geometry is clipped to its face's AK
  material domain, and completed preview status reads `PROCESSED`.
- The checked Overlays command and `Ctrl+H` now affect contour visibility only; their live
  checked state and tooltip also stay synchronized in ribbon overflow. Reload & Reprocess
  preserves the user's camera, while Reset View remains the sole command that restores the home
  orientation and fitted zoom.
- Command-bar widths are measured from their full captions and overflow as complete buttons.
  The four-row viewport HUD, full-height DSTV source table, inspector tabs, inline export controls,
  settings rows, parts-list banners, and grid rows/headers now use responsive or font-aware
  layout metrics with regression coverage. The documented DPI/font/density matrix remains a
  manual publication gate for clipping.
- Overlay diagnostics default off and write outside the repository when explicitly enabled.
- The workbook-level application launcher reuses restored packages and performs a locked
  restore only when dependency inputs change; it remains independent of tests and smoke runs.

### Removed

- The public Experimental Wire STEP route; the beta STEP route now writes a shading-capable,
  product-rooted faceted B-rep with explicit display-approximation and non-analytic metadata.
- Stale serialized WinForms `ImageList` data that triggered BinaryFormatter build warnings.

### Known incomplete gates

- Canonical B currently certifies only plain rectangular stock and a narrow line-only
  rectangular AK subset; full BO/IK/SC/preparation coverage is pending.
- The beta exchange preflight proves its listed closed-manifold, orientation,
  connectivity, and positive-volume invariants, but does not yet test arbitrary
  triangle self-intersections or guarantee printer-profile toolpath generation.
- Canonical I/L certification, analytic production STEP, full blind/countersunk non-canonical
  solid coverage beyond the supported staged plate feature, remaining non-geometry background
  workflows, accessibility/packaging evidence, and
  per-feature manufacturing-dimension certification are pending. Beta exchange files have
  external FreeCAD/CuraEngine consumer evidence as reasonable display approximations.
