# DSTVER

DSTVER is a Windows DSTV/NC1 source inspector, parser, and 3D visualizer. It helps engineers,
operators, and technicians open a part program, understand its source and diagnostics, inspect a
processed 3D model, organize parts, and create STL and faceted STEP files for visual review.
Reasonable visual fidelity to the source is the accuracy target for both display and exchange.

## Open your first part

1. On Windows x64, choose the offline Setup executable or extract the entire portable ZIP
   from [Releases](https://github.com/Nacsez/DSTVER/releases). Both include the .NET desktop
   runtime. Use a graphics driver that supports OpenGL 3.3 Core or newer.
2. Choose **Open Files** or drop your NC1 or DSTV files into the viewer. Pick a part in
   **Workspace Parts**. Once it shows **PROCESSED**, use the **DSTV** tab to select a hole
   or contour line. **Frame feature** brings the highlighted geometry into view.
3. Use **Screenshot** for a picture, or **Export STL** or **Export STEP** for a faceted
   model in millimetres. Review any omissions before saving. **Details** on the result
   shows the full report. Press **F1** anywhere in the main window for the offline manual.

## Processing and display

The viewer reports `NOT PROCESSED`, `PROCESSING`, `PROCESSED`, and
`PROCESSING ERROR` document-lifecycle states while recording detailed source-operation and
geometry evidence separately. Workspace Parts may replace its lifecycle glyph with a distinct
`DISPLAY ISSUE` warning when the final viewport presentation is unusable or knowingly omits or
duplicates a visible source feature. A usable processed model can be exported as a faceted model
for display and visualization.

## Current geometry and exchange posture

- One immutable `SourceSnapshot` captures exact bytes, text, encoding/newlines, line
  index, file metadata, canonical path, and SHA-256. Inspector and parser consume that
  same snapshot.
- Lossless lexemes retain raw fields, suffixes, signs, fabrication codes, and source
  spans. Unsupported standard semantics produce source-linked blocking diagnostics.
- Every manufacturing data row has exactly one operation-accounting record.
- Canonical topology is immutable, double precision, source-owned, and validated with a
  recorded 0.05 mm internal topology tolerance. Product accuracy is assessed on representative visual features.
- UI export routes are centralized. The `Validated STL` and `Faceted STEP`
  routes capture one immutable mesh and write only after coordinate-welded
  preflight proves one closed, consistently oriented, two-manifold component with positive
  volume. Open, duplicate-face/non-manifold, disconnected, or inconsistently wound meshes
  are blocked before destination replacement.
- Both outputs identify themselves as display/visualization models rather than analytic
  or parametric manufacturing models. Display overlays and unapplied operations are excluded.
  STL coordinates use the millimetre convention; STEP carries an explicit millimetre
  representation context.
- AK outer contours and IK openings shape the processed part across the supported section families.
  Select a contour block to highlight its outline or a coordinate row to locate its point or edge.
  See [profile and face support](documentation/DSTV_PROFILE_CODES.md) for stock definitions and limits.
- The normal contour overlay is derived from displayed-solid topology. It does not draw rejected
  `BO`/`AK`/`IK`/`SC` source intent as a hole or cut; those rows remain available in the DSTV
  inspector, operation disclosure, source-linked diagnostics, and logs.
- Export reports reconcile every source row into canonically applied,
  preview-applied/partial, or unapplied/unresolved operation categories; preview-applied
  records make visual representation limits visible instead of silently implying exact feature
  history.
- Faceted STEP is a product-rooted, shading-capable AP203 faceted B-rep. It contains planar
  triangle faces, one closed shell, and a solid representation, but no analytic
  cylinders/cones, parametric sketches, or editable feature history. Actual shaded-mode
  behavior remains a target-CAD manual release check.
- The legacy
  Preview STL and Experimental Wire STEP serializers remain covered as compatibility paths,
  while the topology-gated routes are the normal exchange path.
- Deterministic ASCII/binary STL serialization, internal read-back, cancellation,
  progress, atomic replacement, and output hashing are exercised by the internal canonical STL tests.
  The public exchange routes are verified with independent CAD and mesh readers.

`PROCESSED` means processing completed successfully and produced a usable review model.
Source-linked diagnostics and export reports still disclose faceted, partial, overlay-only,
or unresolved features without adding a qualifier to the normal processing label. Reloading
and reprocessing unchanged source deterministically rebuilds the same geometry evidence.

Start with the concise [`current project status`](documentation/PROJECT_STATUS.md). Product and
interaction behavior that must not regress is captured in the
[`design contract`](documentation/DESIGN_CONTRACT.md); dated audits and validation reports are
historical evidence rather than a newer specification.

## Appearance and workspace

DSTVER uses a modern, Visual Studio-inspired CAD workspace with full-height **Workspace Parts**,
an OpenGL viewport, and a two-tab Header Info/DSTV inspector. Compact checked panel-arrow
utilities beside Help hide or restore the side panels without unloading the active part. Those
two arrows remain visible even when normal command icons are disabled, and visibility/useful
widths persist. The DSTV
tab is a full-height ordered source-line table. The command bar keeps primary file, view,
screenshot, STL, and STEP actions available, while lower-priority actions move into a stable
**More** menu when space is constrained. The **Remove Part** action in the Workspace Parts and
viewport context menus removes only the loaded session entry; it never deletes the NC1 source file.

Workspace Parts keeps filenames clean and uses a grey outlined square, yellow circle, or green
square for not processed, processing, or processed states. An orange warning triangle is used
only when processing leaves no usable display geometry or when a source feature is known not to
appear in the final displayed presentation. Hover names the state; a single affected part exposes
source-linked details through **View Blockers**. Successful processing evidence and export-gate
diagnostics remain out of the normal row status. Ctrl-click toggles action targets, Shift-click
selects a contiguous range, and Ctrl-drag adds targets without changing the part shown in the
viewport. Remove, Reprocess, STL,
and STEP commands operate on that action group; batch exports choose one folder and retain the
displayed part while each eligible mesh is preflighted and written separately.

Viewport-only text and contour markings use separate display-coverage evidence. They can keep a
row green when visibly presented without being mislabeled as part of the solid mesh; export
accounting continues to disclose that overlays are excluded.

Open **Settings → Appearance** to choose **System**, **Light**, or **Dark**, an 8–18 pt font,
Comfortable or Compact density, a custom accent, a **Theme**, black, white, gray, or blue
viewport background, and **None**, **Small**, or **Large** command icons. Small icons are
two-thirds of the rendered text height; Large icons are one-and-a-half times the text height
and are the default. Transparent PNG margins
are normalized at render time without modifying the reviewed source files. The reprocess action
uses the reviewed reset/refresh PNG until dedicated project artwork is approved. New installations follow
the Windows app theme; an explicit Light or Dark choice remains fixed. Accent interaction colors
are derived automatically. Windows High Contrast uses system colors. The live preview is
isolated until **Save**, so Cancel leaves the owning workspace unchanged. Popup and modal
buttons keep readable captions through hover and press in both themes, including neutral Cancel
actions.

Open **Settings → Options** to opt into pre-rendering every part in a multi-file import or to
show/hide the default-on viewport legend. Options also contains reverse viewport zoom and DSTV
line-number preferences. The Settings mouse wheel always scrolls the current page; it does not
change a dropdown merely because the pointer is over it.
Pre-rendering processes parts sequentially in the background without changing the user's tree
selection. A queued selection receives a prompt nominal preview, while each successful detailed
result is retained for as long as that source/options identity remains loaded. Later selections
therefore open without another CPU build or a false processing-state transition, at the cost of
longer batch imports and memory proportional to the processed parts kept in the workspace.

In **Settings → Export**, choose a filename preset or edit the field to add a prefix, suffix,
separator, and supported tokens—for example `CompanyName_{FILENAME}_{DATE}`. Custom masks retain
their text across Save/restart, while path separators, malformed or unknown tokens, and masks
without a dynamic token are rejected before they can become an unsafe or collision-prone
default.

The native Windows frame remains enabled for snapping, resizing, minimizing, and maximizing.
On supported Windows 10/11 builds, its non-client title bar follows the effective dark theme.
See the [`manual UI validation checklist`](documentation/UI_VALIDATION_CHECKLIST.md) for the
theme, DPI, density, font-size, keyboard, and lifecycle-state review matrix.

## Build and test

Requirements:

- Windows x64;
- the .NET 10 LTS SDK pinned by `global.json` and an OpenGL 3.3 Core-capable driver for the viewport;
- PowerShell for the bounded validation runner.

The repository scripts find the pinned SDK on PATH or under `%USERPROFILE%\.dotnet`.
The following manual commands assume that SDK is on PATH.

```powershell
dotnet restore DSTVER.sln --locked-mode
dotnet build DSTVER.sln -c Release --no-restore -warnaserror
dotnet test tests/DSTVER.Tests/DSTVER.Tests.csproj -c Release --no-build --filter "FixtureSource!=Local"
```

The canonical repository-local validation command adds bounded timeouts, process-tree
cleanup, locked restore, warning-as-error build, test artifacts, and a startup smoke:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\validation\Invoke-BuildSmoke.ps1 -Configuration Release
```

See [`documentation/BUILD_VALIDATION.md`](documentation/BUILD_VALIDATION.md) for evidence
locations, filters, timeout policy, and diagnostic logging controls.
The [platform validation record](documentation/validation/2026-11-19-net10-graphics.md) covers the desktop runtime, graphics and independent STL/STEP read-back.

## Offline installer and release packages

The release pipeline produces a self-contained Windows x64 Inno Setup installer. The installer
includes the .NET 10 desktop runtime and application dependencies, so target computers do not
download application prerequisites. Build and verification instructions are in
[`documentation/RELEASE_PACKAGING.md`](documentation/RELEASE_PACKAGING.md).

## Repository layout

- `App/`: application entry point and startup wiring.
- `Core/Domain/`: source snapshot, diagnostics, lifecycle, and operation accounting.
- `Core/Parsing/` and `Core/Semantics/`: lossless source model and typed manufacturing semantics.
- `Core/Geometry/Topology/`: canonical topology, tolerances, and fail-closed validation.
- `Core/Rendering/Camera/`: pure bounds-aware camera and interaction math.
- `Core/Export/`: export contracts/preflight and candidate STL pipeline.
- `UI/`: WinForms presentation and centralized command routing.
- `Infrastructure/`: settings, theming, and application services.
- `tests/DSTVER.Tests/`: redistributable synthetic tests plus local-fixture characterization.
- `documentation/`: architecture, QA handoff, standards mapping, decisions, and evidence.

## Fixture and provenance policy

Project/customer-like NC1 files, generated exports, screenshots, raw logs, and local
standard mirrors are retained locally and excluded from redistributed CI until provenance
and redistribution rights are approved. Tests marked `FixtureSource=Local` exercise that
evidence only on authorized development machines. Synthetic tests and safe minimal cases
remain redistributable.

## Architecture decisions

- [`ADR-0001: Canonical Solid Engine`](documentation/architecture/ADR-0001-canonical-solid-engine.md)
- [`ADR-0002: Topology-Gated Beta Mesh Exchange`](documentation/architecture/ADR-0002-topology-gated-beta-mesh-exchange.md)
- [`ADR-0003: Responsive Geometry Presentation`](documentation/architecture/ADR-0003-responsive-geometry-presentation.md)
- [`ADR-0004: Selection-Independent Multi-Part Processing`](documentation/architecture/ADR-0004-selection-independent-part-processing.md)
- [`ADR-0005: Orthogonal Render Modes and Overlays`](documentation/architecture/ADR-0005-orthogonal-render-modes-and-overlays.md)
- [`ADR-0006: Selective Remote History Reconciliation`](documentation/architecture/ADR-0006-selective-remote-history-reconciliation.md)

Historical audit findings and their original evidence are preserved in the
[`July 2026 audit archive`](documentation/audits/2026-07-09/README.md).

## Project governance

- [`AGENTS.md`](AGENTS.md): repository-wide guidance for contributors and coding agents.
- [`Design contract`](documentation/DESIGN_CONTRACT.md): normative product and UI invariants.
- [`Team development guide`](documentation/TEAM_DEVELOPMENT_GUIDE.md): implementation,
  collaboration, diagnostics, validation, and handoff workflow.
- [`CONTRIBUTING.md`](CONTRIBUTING.md)
- [`SECURITY.md`](SECURITY.md)
- [`CODE_OF_CONDUCT.md`](CODE_OF_CONDUCT.md)
- [`CHANGELOG.md`](CHANGELOG.md)
- [`RELEASE_POLICY.md`](RELEASE_POLICY.md)
- [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md)
- [`Asset provenance and regression gate`](documentation/ASSET_PROVENANCE.md)
- [`Icon and logo artist handoff`](documentation/ICON_ARTIST_HANDOFF.md)

## License

DSTVER is licensed under the [Apache License 2.0](LICENSE). Project attribution is recorded in
[NOTICE](NOTICE). Bundled dependencies remain under their respective licenses; the reviewed
inventory and release-payload process are in
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## Run the interactive application

From the repository root, restore locked dependencies once and run only the application project:

```powershell
dotnet restore DSTVER.csproj --locked-mode
dotnet run --project DSTVER.csproj --no-restore
```

This targets `DSTVER.csproj`; it does not invoke the solution test project or the bounded smoke
runner. Testers using an installed copy should start DSTVER from the installer-created Start
Menu shortcut. F1 opens the bundled offline Help knowledge base.
