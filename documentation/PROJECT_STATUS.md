# Current project status

Last updated: 2026-12-19

This page is the short current-state entry point. Dated records under `validation/` preserve the
evidence for individual runs, while `audits/2026-07-09/` is historical planning input.

## Release preparation

Version 1.0.0 is the proposed first public release. The Windows x64 package uses the
self-contained .NET 10.0.16 runtime. The offline manual covers source selection and
framing, working with groups, visual exchange and recovery. STL and STEP confirmations
surface omissions and partial work. **Details** preserves the full report after export.
The [release policy](../RELEASE_POLICY.md) applies to the exact files selected for publication.
Prior installer results below describe their respective builds.

## Visual cut geometry and intake

The viewer accepts compact numeric/letter records, .nc files and variable comment placement. It models rounded slots from their corner centers and tool diameter, applies signed-radius notch paths, and processes SC end cuts and numbered-plane holes and contours. Geometry tests exercise inclined cuts, hollow-wall selection, plane reuse, preparation depth and bore volume. KA bending and UE camber remain future work. See the [block matrix](DSTV_MATRIX_BLOCK_CODES.md) for the current display behavior.

## Source inspection and review fixes

The development build links NC1 rows to features in the displayed model. Open Files, drag-and-drop and Parts List accept NC1, DSTV and TXT. The STL and STEP dialogs distinguish preview-applied operations from omitted operations. Workspace failures distinguish nominal stock from an empty viewport. The next product review can evaluate these workflows in the running viewer.

## Active stabilization direction

The active phase is consolidation, bug removal, responsiveness, accessibility, and fit-and-finish,
not a wholesale UI redesign. The current [`DESIGN_CONTRACT.md`](DESIGN_CONTRACT.md) behavior,
checked-in implementation, and green regression evidence are the baseline. Stale branches, dated
audits, older screenshots, and remote variants are evidence to review selectively, not current
implementation instructions. Port useful changes incrementally and prove that protected behavior
still passes before integration.

The maintainer selected visualization, organization, and faceted visual exchange as the full
release scope. The platform migration precedes feature/workflow lock-in. Manufacturing
certification and analytic STEP have been removed from the roadmap.
[Accepted decision](architecture/ADR-0009-visual-exchange-and-platform.md)

## Current source baseline

- The platform work starts at the August 17 PR #17 merge, `b812abf`. It includes folder aliases,
  grouping, and the contour and camera fixes. The November maintenance branch moves that tree to
  .NET 10 LTS with an OpenGL 4.6 Core preference and a 3.3 Core fallback.
  [PR #17](https://github.com/Nacsez/DSTVER/pull/17)
- The following commits identify the earlier beta.7 consolidation and installer lineage.

- The beta.7 consolidation was merged to `main` through PR
  [#15](https://github.com/Nacsez/DSTVER/pull/15) as merge commit
  `3d7a60c8fae64ff69ac5099de267405e8ab418d0` on 2026-08-11. Its reviewed head
  `94c3efffe6da6f1d100b27a18484134aaa57eb95` is the merge commit's second parent, and their trees
  are identical. No history was squashed, rebased, or force-pushed.
- The conservatively reviewed local integration is commit
  `65d483b8f1d655852e8eff20b6dd6852ddfe2af8` on
  `agent/review-remote-20260811`. It retains the remote viewport/export additions while repairing
  the interaction and disclosure regressions found during review.
- The beta.7 installer source is clean commit
  `e55688fb028b68c39d165493a49af6a041090548` on
  `agent/ui-polish-english-dstv-icons`. It retains every preceding rendering, geometry, inspector,
  Settings, Help, panel-control, Workspace Parts selection, issue-projection, export, and
  cancellation fix. It also establishes the explicit stabilization baseline and synchronizes all
  live packaging entry points to `0.1.0-beta.7`. Its later commits record validation evidence and
  correct only an environment-dependent test assertion; they do not change the application or
  installer payload.
- The active product and interaction requirements are in
  [`DESIGN_CONTRACT.md`](DESIGN_CONTRACT.md); the current architecture is in
  [`FOUNDATION.md`](FOUNDATION.md) and the accepted [ADRs](architecture/README.md).
- Project code is Apache-2.0. Dependency notices and release-payload legal files remain governed
  by `THIRD_PARTY_NOTICES.md` and `ASSET_PROVENANCE.md`.

## Current platform validation

The local platform build at `a1307be` passed 1,115 full tests and 1,029 redistributable
tests. The Debug and Release builds were warning-free. An RTX 4060 Ti rendered the 15,606-face
HEB400 on both the preferred 4.6 Core and fallback 3.3 Core paths. FreeCAD independently read the
beam and plate STL and STEP files. Both bundled Microsoft runtime frameworks resolve to 10.0.15.
The clean beta.7 development installer and portable archive passed the local packaging checks.
[November validation record and hashes](validation/2026-11-19-net10-graphics.md)

## Proposed sequence to public release

| Stage | Work and completion evidence |
| --- | --- |
| Platform migration | Local build, driver, export, dependency and packaging checks passed. Review the maintenance branch and run the hosted Windows workflow on the proposed integration commit. |
| Feature and workflow lock-in | The maintainer selects supported profiles and visual features, source and parts organization workflows, export expectations, and named receiving viewers. Record a representative fixture and expected visible result or disclosed omission for each claim. |
| Release-candidate qualification | Exercise the agreed workflows at target DPI and on representative Intel, AMD and NVIDIA drivers. Open exports in the named viewers, verify clean offline install, upgrade and uninstall, and close release-blocking defects. |
| Public distribution | Select the supported version, release channel, signing and support arrangements. Build and sign the exact release artifacts, generate the SBOM, checksums and provenance, verify download and installation, then obtain maintainer approval to publish. |

## August stabilization evidence

The beta.7 stabilization candidate passed the connected canonical Release
pipeline with the .NET 8.0.422 SDK, locked restore, NuGet vulnerability audit, zero-warning build,
**902/902** tests, a five-second application startup, and verified process cleanup. The final
guidance and release-configuration focus passed **12/12**; the preceding Workspace Parts focus
passed **146/146** before its full gate. Independent review found no blocking issue in the
stabilization/version patch.

PR #15 GitHub CI run `31559455078` passed locked restore, warning-as-error Debug and Release
builds, and **819/819** redistributable tests against reviewed head `94c3efff`. The first CI run
correctly exposed a test that assumed every display could show the full preferred Settings size;
the test now preserves the exact `1290 x 1020` logical default while accepting Windows working-area
clamping and enforcing the responsive minimum.

Exact source identity, commands, run directories, summary hashes, package hashes, and open manual
checks are recorded in
[`validation/2026-08-11-beta7-stabilization-installer-validation.md`](validation/2026-08-11-beta7-stabilization-installer-validation.md).
The detailed Workspace Parts review remains in
[`validation/2026-08-11-workspace-selection-display-issue-refinement-validation.md`](validation/2026-08-11-workspace-selection-display-issue-refinement-validation.md).

## Integrated capability

- Exact source capture, lossless parsing, source-linked diagnostics, operation accounting, and
  conservative capability gating remain implemented.
- Coherent nominal geometry appears promptly; detailed work is selection-independent and
  retained per loaded identity. Processing states remain simple and deterministic.
- The four surface modes, independent contour Overlay, persistent marking layers, scroll-aware
  Parts List selection, reviewed PNG icon system, responsive layout, optional orientation aids,
  and offline searchable Help remain protected by regression tests.
- Contour visibility is zoom-stable through unbiased strict depth testing and projected-AABB
  camera clip planes. Light theme uses bright pink visible edges with muted green hidden/X-ray
  evidence; Dark theme retains yellow visible physical edges with muted blue hidden/X-ray
  evidence. The translucent surface owns a separate palette role and remains blue. All four
  surface modes shade triangle normals so cut walls, hole interiors, countersinks, and bevels
  remain readable.
- The normal physical overlay follows displayed-solid topology in both directions. Unapplied
  `BO`/`AK`/`IK`/`SC` source intent stays in source-linked disclosure and logs instead of appearing
  as an uncut ring/path, while integrated I-section internal cuts derive feature edges from final
  topology. A separate pre-feature stock mesh remains available for validation and dimensional
  comparisons.
- Classic remains the default clickable orientation cube. Users may opt into six-axis
  Directional Arrows, choose a persisted widget size from 1-5, and independently show the
  nearest-face HUD line.
- The viewport context menu supplies session-only **Remove Part**, six canonical face commands,
  and Reset View. Right drags pan consistently across the render surface and HUD/overlay
  controls, and cube clicks promote smoothly to orbit once the DPI-aware movement threshold is
  crossed.
- Left-drag orbit and wheel zoom use short bounded input smoothing. Orbit deltas normalize to
  logical pixels across DPI, exact input is conserved, and movement stops without inertia or
  post-input drift.
- Workspace Parts now uses the full left-pane height; the timestamp-only Import Queue is gone.
  Checked pane utilities immediately before Help fully hide or restore Workspace Parts and the
  two-tab Header Info/DSTV inspector, including persisted visibility and last useful expanded
  widths. Reviewed mirrored arrows remain visible in None/Small/Large, with None using the Small
  text-relative size instead of an L/R caption fallback. The inspector no longer
  duplicates command-bar export actions, and DSTV is a full-height source-ordered table without
  the former Search or Line Information surfaces.
- The command-bar Faces dropdown sits between Reset View and Render Mode. It and the viewport
  right-click Faces menu dispatch the same Top, Bottom, Left, Right, Front, and Back commands, so
  target/zoom preservation and camera behavior have one implementation. Its measured small
  downward caret cannot overlap the caption at supported font/density/icon settings.
- Workspace Parts filenames no longer carry bracketed lifecycle labels. Text-relative vector
  glyphs distinguish not processed, processing, and processed states. Orange is reserved for a
  no-usable-geometry processing failure or a source feature absent from the final presentation;
  successful preview-applied/canonical evidence and export/certification gates keep usable rows
  green. One affected part can open a source-linked View Blockers explanation with effect and
  remediation.
  Viewport-only SI/KO/PU coverage is tracked independently so visible markings do not create a
  warning, while solid/export accounting still truthfully reports that overlays are excluded.
- The displayed part is independent from the Ctrl/Shift/Ctrl-drag action group. Remove,
  Reprocess, STL, and STEP share that group across ribbon and context menu without cycling the
  viewport; right-click, Menu, and Shift+F10 expose the same commands. Removal corrects active
  pre-render ledgers, and batch exports revalidate exact retained source/payload provenance before
  each atomic write.
- Settings includes persisted PNG/JPEG/BMP screenshot defaults and editable preset-backed
  screenshot/STL/STEP naming masks using custom literals, source, date/time, and NC1 header
  fields. Appearance, Paths, Export, and the consolidated Options tab retain a normal resizable
  frame and scrollable content across supported font, density, and DPI transitions. Options
  includes reverse zoom, DSTV line numbers, pre-rendering, and a default-on viewport-legend
  toggle; wheel input scrolls the page without changing hovered dropdown values.
- Application-owned and AntdUI-owned current UI is English. AntdUI's seven text-edit context
  commands are supplied by the startup localization provider rather than relying on culture
  selection alone.
- Validated STL (Beta) and Faceted STEP (Beta) remain display/visualization export routes guarded
  by the documented closed-manifold preflight. Their required beta filename disclosures are
  enforced after Save-dialog edits, and any redirected existing target requires an explicit
  replacement confirmation.
- The viewer now applies AK and IK on planar profile walls, lipped and PR-defined sections,
  and developed RO/RU sections. The geometry, line inspector and exchange checks are documented
  in the [contour validation record](validation/2026-11-20-profile-contours.md).
- Validated `I`, `U`, and `M` fallback recovery keeps individually resolvable through holes in the
  physical solid independently of Overlay visibility. The same nominal-wall recovery now covers
  unambiguous `L` Front/vertical-leg and Bottom/horizontal-leg through holes. Unsupported work
  remains blocked and source-linked without entering the normal physical overlay.

## August installer reference

The August verified installer is the self-contained/offline beta.7 development/test package built
from clean commit `e55688fb028b68c39d165493a49af6a041090548`. The complete Release gate passed
**902/902** tests; the package pipeline passed **819/819** redistributable tests, published-layout,
legal, icon, Help, and hash validation, published startup, and disposable Inno
install/start/uninstall cleanup. The installer is 52,310,226 bytes with SHA-256
`9a6793b455efffe1b8d775a37e36ff1bcc49e01451d084991c43dcdf98d13e2d`.

Its exact evidence is in
[`validation/2026-08-11-beta7-stabilization-installer-validation.md`](validation/2026-08-11-beta7-stabilization-installer-validation.md).
It is not a signed publication release candidate under [`../RELEASE_POLICY.md`](../RELEASE_POLICY.md).

## Open gates

The next product decision is the maintainer's full feature and workflow review. Set the claimed
profiles, visible features, known omissions and target viewers then. Qualify that scope on a clean
offline Windows machine and representative GPUs, finish the interactive checks below, and tie
the release notes, support policy, SBOM, signing and provenance to the exact public candidate.

- Exercise the new orientation-widget sizes, nearest-face HUD, viewport context menu, overlay
  right-drag, cube click/orbit threshold, Settings resize/snap, and 18 pt to 8 pt transition on
  the target DPI/font/density/theme matrix.
- Exercise all four side-panel visibility combinations, drag/hide/restore both widths, restart while
  each panel is hidden, and confirm selection, retained geometry, background progress, camera,
  responsive command placement, and ribbon export commands remain unchanged. Repeat the pane
  arrows in None/Small/Large and confirm persistent, centered artwork. Compare all
  six ribbon Faces choices with their viewport right-click equivalents.
- Right-click representative AntdUI text inputs and visually confirm all context-menu commands
  are English. Exercise the source-only DSTV table and the enlarged Settings default on both a
  normal display and a constrained/high-DPI working area.
- Exercise the four-tab Settings layout, custom naming text/save/restart and invalid-mask
  corrections, wheel behavior over closed/open dropdowns with a mouse and precision touchpad,
  default-on viewport-legend persistence/isolation, and a simulated settings-write failure on
  the target DPI/font/density/theme matrix.
- Exercise every Workspace Parts glyph and a real source-linked blocker; verify Ctrl/Shift/
  Ctrl-drag groups while scrolling, right-click inside/outside the group, Menu/Shift+F10 access,
  and single/group Remove, Reprocess, STL, and STEP without viewport selection changes. During
  pre-rendering remove some and then all tracked rows and confirm footer totals never count or
  resurrect intentionally cancelled work.
- At the supported font/density/DPI/theme matrix, confirm the measured Faces caret never overlaps,
  persistent pane arrows remain centered in None/Small/Large, and Clear All, export, and View
  Blockers buttons never clip. Hover every popup/default action in both themes, especially
  Light-theme Cancel, and confirm its caption remains readable. Batch-export mixed
  eligible/blocked parts and verify per-item
  summaries, non-colliding disclosure names, cancellation, and stale-source rejection.
- Save real PNG, JPEG, and BMP screenshots; verify their encoders, signatures, dimensions,
  persisted defaults, token expansion, suffix enforcement, and replacement-confirmation flow.
- Repeat the overlay-off and overlay-on I/U/M visual checks in all four surface modes on target
  OpenGL drivers. In Light and Dark themes, zoom long members through the complete allowed range
  and confirm rear contours never switch to the visible style; confirm Translucent Blue remains
  blue. Add `L` Front/Bottom through-hole checks and an I-section integrated internal-cut check:
  no overlay ring/path may lack a displayed-solid feature, and no applied internal boundary may
  be absent from the overlay. Exercise short and continuous orbit/zoom at 100/150/200% DPI and
  verify smooth exact settlement without drift. The automated mesh/overlay/camera tests remain authoritative for
  code-level behavior, but no framebuffer golden-image harness exists.
- Install the selected candidate on a separate offline target computer and repeat launch, OpenGL-driver behavior,
  file-association, upgrade/repair, and uninstall checks outside the build machine.
- Continue independent STL/STEP consumer checks after any geometry, topology, serializer, or
  exchange-metadata change.
- Repeat connected dependency auditing and all publication-policy gates against the exact source
  and artifact set selected for publication.

No dated evidence file should be called "live." Update this page when the current baseline,
verified package, or open publication gates change.
