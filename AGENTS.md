# DSTVER repository guidance

This file applies to the entire repository. It is written for coding agents and human
contributors who need a reliable starting point without depending on files outside this clone.

## Read this before changing the project

Use the following authority order when sources disagree:

1. The maintainer's current request and an accepted decision made for that work.
2. [`documentation/DESIGN_CONTRACT.md`](documentation/DESIGN_CONTRACT.md) for product,
   interaction, rendering, processing, Help, and packaging invariants.
3. [`documentation/PROJECT_STATUS.md`](documentation/PROJECT_STATUS.md) for the current tested
   baseline and open gates, plus accepted records in
   [`documentation/architecture/`](documentation/architecture/) for long-lived architecture
   decisions.
4. [`documentation/FOUNDATION.md`](documentation/FOUNDATION.md), current code, and passing
   regression tests for implemented behavior.
5. Dated audit and validation records as evidence of what was tested at that point in time.

Dated audits are not the current product specification. Do not restore an old label, workflow,
or visual treatment merely because it appears in historical evidence. If the current contract
and implementation disagree, stop, document the discrepancy, and resolve it explicitly.

DSTVER's product goal is visual inspection, organization, and exchange of a reasonably
accurate processed model. Apply that same standard to STL and faceted STEP. The maintainer
retired manufacturing-grade output for the product in [ADR-0009](documentation/architecture/ADR-0009-visual-exchange-and-platform.md).

## Stabilization notice

Recent regressions came from treating stale branches, older screenshots and audits, and broad UI
replacements as current direction. Until the maintainer explicitly approves a new redesign, the
checked-in design contract, current implementation, and passing regression tests are the baseline.

Do not replace MainForm, Settings, Workspace Parts, Parts List, Help, or related UI wholesale.
Review older or remote work for specific improvements and port only those improvements
incrementally. Current work is stabilization and fit-and-finish: reproduce the defect, make the
smallest coherent correction, preserve unrelated behavior and appearance, add focused regression
coverage, run the applicable UI and full validation gates, and record the evidence. If a requested
change conflicts with the baseline, document and resolve that decision instead of inferring a
redesign.

For DSTV/NC1 semantics, follow
[`documentation/DSTV_SOURCE_POLICY.md`](documentation/DSTV_SOURCE_POLICY.md). The checked-in
standard PDF is normative; its text extraction is only a search aid.

## Non-regression baseline

Do not change these behaviors incidentally:

- The UI uses only `NOT PROCESSED`, `PROCESSING`, `PROCESSED`, and `PROCESSING ERROR` as
  user-facing processing states. Internal diagnostic and exchange identifiers may retain
  fidelity terminology, but the normal UI and Help do not label a part “approximate.”
- Render Mode selects one of Translucent Blue, Light Grey, Colored Faces, or Metal Material.
  Overlays independently toggles only inspection contours. Light theme uses bright pink visible
  contours with muted green hidden/X-ray evidence; Dark theme uses bright yellow visible contours
  with muted blue hidden/X-ray evidence. Translucent Blue remains a separate blue surface
  presentation. Geometry and text markings remain visible in every combination. Every surface
  mode applies lightweight normal-based shading so hole walls, cuts, and bevels remain legible.
- The normal contour overlay is physical evidence, not a second source-intent preview. Every
  stock, hole, cut, or internal-feature contour it presents must exist in the displayed solid.
  Unapplied or rejected `BO`/`AK`/`IK`/`SC` rows remain source-linked in diagnostics, operation
  disclosure, and logs; they must not appear as viewport rings or paths. Preserve the separate
  pre-feature `ProfileBoundarySourceMesh` used for dimensional/validation checks and the
  topology-faithful `FeatureEdgeSourceMesh` used to derive displayed feature edges.
- Visible/hidden contour classification is camera- and zoom-stable: derive clip planes from the
  projected scene AABB and use unbiased, strict depth testing for the visible pass. Orbit deltas
  are DPI-normalized, and orbit/zoom input may use only short bounded smoothing that drains to the
  exact requested result without inertia or post-input drift.
- The Classic clickable orientation cube remains the default. Directional Arrows and the
  nearest-face HUD line are independent opt-in display aids.
- Command artwork uses the reviewed light/dark PNG assets. Icon choices are None, Small, and
  Large; sizing stays relative to rendered text, icons remain present across toggle/disabled
  states, and the complete icon/text block stays vertically centered. Dropdown affordances use
  a measured small downward caret; do not restore AntdUI's overlapping right-arrow treatment.
  The two pane-arrow utilities are the deliberate exception to None: they always show their
  mirrored arrow symbols and never fall back to visible L/R captions.
- Every supported 8–18 pt font, Compact/Comfortable density, and 100/150/200% DPI combination
  must remain usable. Text must wrap, scroll, resize, or move into overflow; it must not be cut
  off. Buttons use their final captions for two-dimensional measurement and retain readable
  foreground/background contrast in normal, hover, pressed, toggled, and disabled states. The
  footer measures its lifecycle and progress percentage, stacks at narrow widths, and never
  substitutes clipped text for important processing state. This lifecycle-state contract applies
  globally to popup and modal default buttons too: neutral actions such as **Cancel** must remain
  readable when hovered in both Light and Dark themes.
- The folder-browser Parts List keeps its scroll-aware table gestures, sorting, filtering, Best
  Fit, and saved layout. In main-window Workspace Parts, an unmodified single selection alone
  changes the displayed part. Ctrl-click toggles individual action targets, Shift-click selects
  an anchored contiguous range, and Ctrl-drag adds several targets without changing the
  viewport/inspector.
  Remove Part, Reprocess, STL, and STEP use that action group; View Blockers is single-part only.
- Workspace Parts rows show scalable shape-and-color lifecycle glyphs instead of appended status
  labels: grey outline = not processed, yellow circle = processing, and green square = processed.
  An orange warning triangle is reserved for a display issue only: processing failed with no
  usable display geometry, or a source feature is known not to appear in the final displayed
  presentation. Hover/accessibility text names the state. A warning must open a source-linked
  explanation with consequence and remediation. Successful preview-applied/canonical processing
  evidence and export/certification diagnostics remain in logs and export gates; they do not make
  a normally displayed part orange.
  Viewport-only SI/KO/PU marking coverage is tracked separately from solid/export operation
  accounting. Never mark an overlay as `Applied` or `PreviewApplied` solid geometry merely to
  keep its Workspace Parts row green; exports exclude overlays and must continue to say so.
- Multi-part processing does not take over selection or the UI thread. A queued selection shows
  its nominal preview; a completed loaded part reuses its retained result without a false
  `PROCESSING` transition. Reprocess is the explicit cache/result invalidation action. Removing
  parts must abandon their active batch-ledger revisions before cancellation so the footer never
  counts an intentional removal as a failure or resurrects progress for an unloaded part.
- The bundled Help system is a searchable, fully offline knowledge base written for a first-time
  user. Workspace Parts removal is session-only and never deletes source files.
- The right inspector contains Header Info and a full-height, source-ordered DSTV line table only.
  Do not restore the redundant Export tab, DSTV Search/filter header, or Line Information panel;
  built-in application edit menus remain English until a deliberate localization pass.
- Settings remain versioned, normalized with diagnostics, and written atomically. Their tabs are
  Appearance, Paths, Export, and one Options tab. Options retains reverse zoom, DSTV line numbers,
  pre-rendering, and the default-on viewport legend; do not restore the removed compact-command,
  status-hint, or reset-layout controls. The Settings wheel scrolls the page and never mutates a
  hovered dropdown. Separate STL/STEP folders, viewport backgrounds, and all appearance choices
  remain preserved. Do not re-expose a hidden compact-bar command or make footer hints obey the
  preserved legacy keys; density and responsive overflow own ribbon layout, and footer hints stay
  visible. Save an isolated candidate before touching the shared runtime snapshot; failed writes
  and Cancel must leave the owning workspace unchanged.
- Export naming controls remain editable dropdowns. Presets are suggestions; custom prefixes,
  suffixes, separators, and supported tokens must round-trip unchanged apart from surrounding
  whitespace without a stale selected preset taking precedence. Reject invalid masks visibly
  before closing Settings.
- Public-beta STL and faceted STEP outputs are display/visualization exchange models and stay
  behind their topology and operation-disclosure gates. Do not imply fabrication certification.
- The Windows installer remains self-contained for application/runtime dependencies. A display
  driver update may be offered through Windows, but Setup does not silently download the app.

The complete rationale and verification map are in
[`documentation/DESIGN_CONTRACT.md`](documentation/DESIGN_CONTRACT.md).

## Working method

Before editing:

1. Inspect `git status`, the relevant tests, and the current implementation. Preserve unrelated
   or pre-existing work.
2. State the user-visible outcome, non-goals, affected pipeline stages, and contracts at risk.
3. Search history and dated validation records when a regression is suspected, but port fixes
   selectively against the current architecture. Do not replace current UI files wholesale.
4. Coordinate ownership before multiple contributors touch a conflict hotspot such as
   `MainForm.State.cs`, `MainForm.Rendering.cs`, `MainForm.GeometryProcessing.cs`,
   `DstvGeometryBuilder.cs`, or `DstvPartParser.cs`.

During implementation:

- Keep source snapshots immutable and preserve source-linked diagnostics and operation
  accounting.
- Prefer small, testable changes with explicit state transitions. Do not introduce hidden
  mutable global state or selection-driven background work.
- Preserve logging that explains source identity, cache decisions, processing generations,
  normalization, export gates, and failures. High-volume tracing must be opt-in, bounded, and
  written outside tracked source directories.
- Fail closed for unresolved manufacturing semantics and export eligibility. Keep those technical
  diagnostics and export gates intact, but do not promote them to a Workspace Parts warning unless
  they meet the display-issue rule above. Any user-visible warning must explain what happened and
  point to source context when available.
- Update user Help, design/architecture guidance, tests, and release notes in the same change
  when their behavior changes.

Follow [`documentation/TEAM_DEVELOPMENT_GUIDE.md`](documentation/TEAM_DEVELOPMENT_GUIDE.md)
for the impact map, debugging evidence, collaboration protocol, and handoff requirements.

## Validation and handoff

Run focused tests while editing, then the repository-local bounded validation command before a
code handoff:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\validation\Invoke-BuildSmoke.ps1 -Configuration Release
```

Use `-TestFilter "FixtureSource!=Local"` when only redistributable fixtures are available. A
network-isolated run may use `-SkipNuGetAudit`, but it does not replace a connected dependency
audit before publication. See [`documentation/BUILD_VALIDATION.md`](documentation/BUILD_VALIDATION.md).

UI changes also require the applicable scenarios in
[`documentation/UI_VALIDATION_CHECKLIST.md`](documentation/UI_VALIDATION_CHECKLIST.md). Record
the exact command, commit, SDK, test counts, duration, fixture provenance, and any remaining
manual checks. A build that merely starts, a nonempty export, or a plausible screenshot is not
sufficient evidence by itself.

Do not commit customer/project NC1 files, generated exports, screenshots, raw logs, local
standard mirrors, build artifacts, secrets, or machine-specific paths. Do not push, tag,
publish an installer, rewrite history, or weaken a release gate without maintainer authority.
