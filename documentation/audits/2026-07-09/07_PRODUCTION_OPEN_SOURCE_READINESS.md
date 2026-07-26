# Production and open-source readiness

## Product positioning

DSTVER can become a valuable open-source manufacturing viewer, but a production inspection tool must make uncertainty impossible to overlook. The current interface can show a nominal part and a warning count even when features were ignored, approximated, or replaced by fallback geometry. That is acceptable for development diagnostics only.

Public documentation should define the boundary clearly:

- a viewer/inspection tool, not a CNC toolpath generator;
- which DSTV profiles, blocks, faces, and feature combinations are certified;
- which are preview-only or unsupported;
- how units, coordinate conventions, and tolerances are handled;
- what “validated” means and what it does not guarantee;
- how to report a misrender with a sanitized file and diagnostic bundle.

## Document and import state

### One immutable source snapshot

The current import flow reads raw lines once, then the parser reopens the path. If the file changes between reads, the source inspector and geometry can describe different bytes. Duplicate import can also select a stale node rather than reload it.

Create a `SourceSnapshot` containing canonical path, bytes/text, detected encoding, file metadata, SHA-256, and line index. Parse, display, diagnose, and build from that immutable snapshot. A reload creates a new snapshot and visibly marks changed content.

### Explicit lifecycle

Model states rather than a few booleans:

```text
SourceLoaded
  -> ParsedComplete | ParsedIncomplete | ParseFailed
  -> GeometryExact | GeometryApproximate | GeometryUnsupported | GeometryFailed
  -> ExportValidated | ExportBlocked
```

Commands subscribe to this state. A selected file is not automatically a valid part, and a valid header is not automatically valid geometry.

## Persistent manufacturing diagnostics

Warnings currently collapse to counts/status hints and can be hidden. Add a persistent diagnostics panel with:

- severity and stable code;
- stage: source, parse, semantic normalization, geometry, rendering, validation, export;
- feature/profile/face;
- source row and columns, with click-to-navigate;
- exact consequence: informational, preview approximation, or export blocked;
- raw versus normalized value where relevant;
- suggested remediation.

Critical warnings must never obey a “show status hints” preference. The status bar may summarize, but the part should also carry a visible badge such as `VALIDATED`, `APPROXIMATE`, `UNSUPPORTED`, or `INVALID` in the viewport and parts list.

## Critical information at a glance

For a manufacturing viewer, the inspector should expose:

- part/order/drawing/position identifiers;
- profile code and normalized section dimensions;
- length and units;
- material/quality and quantity where present;
- feature counts by face and type;
- compound holes, slots, blind features, contours, end cuts, markings, and preparations;
- unsupported/ambiguous operation count;
- model bounds and geometry status;
- source hash and application/version when collecting evidence;
- export eligibility and the exact reason when blocked.

Provide filters to move among source rows, semantic features, diagnostics, and highlighted geometry. Selecting any one should cross-highlight the others using the stable feature ID.

## UI correctness gaps

### Commands

Inline Export-tab buttons call handlers directly and remain enabled independently of command-strip eligibility. Bind every toolbar, ribbon, menu, keyboard shortcut, and inline control to the same command object and revalidate at execution time.

Global Delete should not remove a part while a text editor/search box has focus. Define command scopes and keyboard accessibility explicitly.

### Import and status

- Import can overwrite a meaningful parse/build warning with a generic “Imported” status.
- Raw-file reads occur outside the current parsing exception boundary.
- Open dialog, drag/drop, and Parts List use inconsistent extension rules.
- Parts List reports selected rows as imported even when the underlying void event cannot return a structured result.

Centralize content sniffing/extension policy and return an `ImportResult` per file: imported, duplicate, unsupported, malformed, unreadable, cancelled. Preserve the previous valid document on failure.

### Settings/workspace

- Compact command-bar state exists in both settings and workspace JSON, and applying workspace state can override the settings selection.
- `ImportPath` is stored but is not used to initialize the file picker.
- INI settings are rewritten directly and non-atomically.
- some numeric settings are not fully bounded on load.

Choose one source of truth for each preference. Version the schema, validate/clamp inputs, write to a temporary file then replace, keep a backup, and show a recoverable warning on corruption/read-only storage.

### Parts List and inspector

Large-library scanning and file reads are synchronous, uncancelled, and insufficiently exception-contained. Filtering and layout persistence can cause excessive INI writes. The source-search control can exceed the normal inspector width.

Use background/cancellable enumeration, read only needed header rows, debounce filtering, batch UI updates, and persist layout on close or after a quiet interval. Test minimum window size, long paths/names, Unicode, and high DPI.

### Orientation/status/help

Help claims six-face cube snapping although picking is currently unreliable. The initial oblique view can be labeled Front. Generate or test help/capability tables against actual command and feature metadata so documentation does not drift from code.

## Responsiveness and resource safety

Geometry currently runs synchronously in selection/paint paths, and logs show realistic builds taking tens of seconds. Move parse, semantic normalization, geometry, tessellation, validation, thumbnailing, Parts List scanning, and export to cancellable background operations where appropriate.

Requirements:

- progress by stage and feature count;
- cancellation with bounded latency;
- generation/version token so stale results cannot replace a newer selection;
- time and memory budgets;
- no GL work off the valid context thread—build CPU data separately and upload safely;
- cached results keyed by source hash, options, and algorithm version;
- bounded cache and explicit disposal of GL/native resources.

## Error containment and support bundle

Add release-grade exception boundaries for UI thread, unobserved tasks, OpenGL initialization/rendering, background geometry, settings, and export. Do not continue certified operation after an unknown geometry exception.

A user-generated diagnostic bundle should include, with consent:

- app version/commit, OS, locale, GPU/driver/OpenGL version;
- sanitized settings and active geometry options;
- source hash and optionally the source file only when the user explicitly includes it;
- parse/geometry/export diagnostics and timings;
- validation report;
- screenshot/view state if requested;
- recent bounded logs with local paths and personal/project data redacted.

Document privacy behavior. Supplied fixtures/logs contain original paths and project/order-like identifiers, so provenance and redistribution permission must be reviewed before a public repository release.

## Accessibility and manufacturing usability

- Keyboard access for all commands, canonical views, diagnostics navigation, and parts/features.
- Visible focus and logical tab order.
- Tooltips and accessible names for icon-only buttons.
- Do not encode validation solely by red/green or line color; add symbols/text/patterns.
- Contrast testing for dark/light themes and selection/feature overlays.
- High-DPI testing at 100/150/200%, font sizes through at least the UI's intended upper bound, and minimum window dimensions.
- Configurable line width/point size without changing geometry semantics.
- Locale-aware UI while DSTV and export numeric grammars remain invariant.
- Clear unit display beside every dimension and measurement.

## Measurements and inspection behavior

If measurement tools exist or are added, they must query canonical geometry/features, not GPU vertices alone. Snap choices should identify vertex/edge/face/feature and report the tolerance/approximation when sampling tessellation. Measurements should be copyable with units and link back to source features.

Recommended manufacturing summary checks:

- overall dimensions and profile section;
- feature center-to-reference distances;
- diameters, slot dimensions/orientation, depths, shoulders, and preparation angles/lands;
- minimum edge distance and obvious infeasible feature warnings;
- source-versus-model operation count.

These are inspection aids; label any inference not explicitly present in the DSTV source.

## Repository and documentation gaps

The repository has an MIT-style license text, but the public project package still needs a deliberate governance set:

- substantial README with screenshots, purpose, prerequisites, build/run/publish steps, OpenGL requirement, supported matrix, limitations, and safety statement;
- CONTRIBUTING with test/fixture/privacy requirements;
- SECURITY with supported versions and private disclosure route;
- CODE_OF_CONDUCT;
- CHANGELOG/release policy and semantic versioning approach;
- THIRD_PARTY_NOTICES and complete dependency/license inventory;
- architecture and ADRs for semantic model, tolerances, geometry kernel, STEP schema, and support matrix;
- fixture provenance/license manifest and sanitized test data policy;
- issue templates for misrender, parser dialect, crash, and interoperability report.

Several existing capability/help documents are stale or contradictory. Regenerate the post-fix profile/block matrix from machine-readable capability metadata and add tests that all help commands/links and supported-feature claims correspond to code.

## Build, CI, and supply chain

Confirmed gaps include no committed `packages.lock.json`, no pinned `global.json`, mutable major tags for GitHub Actions, warnings not treated as errors, and CI limited to restore/build/test. The workbook also contains build outputs, binaries, logs, screenshots, and local path evidence that should not be part of a clean source or release archive.

Production pipeline requirements:

- clean checkout and explicit allowlisted publish inputs;
- pin supported .NET SDK and restore packages in locked mode;
- pin third-party CI actions to reviewed immutable SHAs;
- formatting/analyzers and an intentional warning policy;
- unit/integration/export/benchmark test stages;
- direct and transitive dependency vulnerability audit;
- license/third-party notice generation and review;
- reproducible version/commit metadata;
- framework-dependent versus self-contained and supported RID policy;
- clean Windows VM installer/portable smoke tests;
- code-sign executable/installer where distributed;
- checksums, SBOM, provenance/attestation, and retained validation reports;
- dependency update policy and release rollback plan.

If a native CAD kernel is adopted, add architecture/RID packaging, native DLL integrity, licensing/source-offer obligations, and a clean-machine load test to every release gate.

## Platform compatibility matrix

Define and test:

- supported Windows desktop/server versions and x64/ARM policy;
- minimum .NET runtime or self-contained package;
- OpenGL minimum and fallback behavior;
- integrated/discrete GPU and remote desktop/VM behavior;
- common display scaling and multi-monitor configurations;
- file sizes, long paths, network/share read behavior, and read-only sources;
- locale/number formats.

On unsupported OpenGL, show a useful diagnostic rather than a blank/crashed viewer. Consider a safe software/2D fallback only if it can preserve the product's inspection status accurately.

## Public-beta gate

Before calling the project production-ready or inviting manufacturing reliance:

- publish the certified profile/face/feature matrix;
- pass exact geometry and independent export tests for every certified cell;
- make approximate/unsupported status persistent and export-blocking;
- meet interactive performance and cancellation budgets;
- complete a clean signed/checksummed release pipeline;
- review fixture/source licensing and privacy;
- complete accessibility/high-DPI and clean-machine platform testing;
- provide a responsible security/support process and clear limitation statement.
