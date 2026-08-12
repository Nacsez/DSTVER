# Current project status

Last updated: 2026-08-11

This page is the short current-state entry point. Dated records under `validation/` preserve the
evidence for individual runs, while `audits/2026-07-09/` is historical planning input.

## Current source baseline

- GitHub `origin/main` was fetched and fast-forwarded to
  `0cfaaf9608de99b15961b45e6e08b9a9418b5192` on 2026-08-11. That history includes the
  non-plate through-hole recovery through merge commit
  `cd665d49f6e487947265a579a1c8f99571f4dc9b`.
- The conservatively reviewed local integration is commit
  `627186d1528b29f0f4884ce14700cd544f0fe6ab` on
  `agent/review-remote-20260811`. It retains the remote viewport/export additions while repairing
  the interaction and disclosure regressions found during review.
- The current verified Settings/fit-and-finish source candidate is commit
  `7a1af62a2b2511c5182a43c622a5a4282ff19810` on
  `agent/ui-polish-english-dstv-icons`. It retains the preceding inspector/localization/panel-icon
  work and adds editable export naming, the consolidated Options tab, default-on viewport-legend
  control, safe Settings wheel routing, transactional Settings persistence, retired redundant
  compact/status behaviors, and the complete icon-artist handoff without changing processing,
  geometry, rendering, or export ownership.
- The active product and interaction requirements are in
  [`DESIGN_CONTRACT.md`](DESIGN_CONTRACT.md); the current architecture is in
  [`FOUNDATION.md`](FOUNDATION.md) and the accepted [ADRs](architecture/README.md).
- Project code is Apache-2.0. Dependency notices and release-payload legal files remain governed
  by `THIRD_PARTY_NOTICES.md` and `ASSET_PROVENANCE.md`.

## Latest verified source candidate

The Settings/fit-and-finish candidate passed the connected canonical Release pipeline with the
.NET 8.0.422 SDK, locked restore, NuGet vulnerability audit, zero-warning build, **829/829**
tests, a five-second application startup, and verified process cleanup. Its final integrated
Settings/naming/legend/Help/documentation/asset focus passed **199/199** before the full gate;
independent runtime and documentation reviews passed 151/151 and 87/87 respectively after their
findings were corrected, then reported no remaining blocker.

Exact commits, review findings, commands, run directories, summary hashes, CI evidence, and open
manual checks are recorded in
[`validation/2026-08-11-settings-options-editable-naming-artist-handoff-validation.md`](validation/2026-08-11-settings-options-editable-naming-artist-handoff-validation.md).
No installer or publication artifact was produced from this candidate.

## Integrated capability

- Exact source capture, lossless parsing, source-linked diagnostics, operation accounting, and
  conservative capability gating remain implemented.
- Coherent nominal geometry appears promptly; detailed work is selection-independent and
  retained per loaded identity. Processing states remain simple and deterministic.
- The four surface modes, independent contour Overlay, persistent marking layers, scroll-aware
  Parts List selection, reviewed PNG icon system, responsive layout, optional orientation aids,
  and offline searchable Help remain protected by regression tests.
- Classic remains the default clickable orientation cube. Users may opt into six-axis
  Directional Arrows, choose a persisted widget size from 1-5, and independently show the
  nearest-face HUD line.
- The viewport context menu supplies session-only **Remove Part**, six canonical face commands,
  and Reset View. Right drags pan consistently across the render surface and HUD/overlay
  controls, and cube clicks promote smoothly to orbit once the DPI-aware movement threshold is
  crossed.
- Workspace Parts now uses the full left-pane height; the timestamp-only Import Queue is gone.
  Checked pane utilities immediately before Help fully hide or restore Workspace Parts and the
  two-tab Header Info/DSTV inspector, including persisted visibility and last useful expanded
  widths. Reviewed mirrored arrows remain visible in None/Small/Large, with None using the Small
  text-relative size instead of an L/R caption fallback. The inspector no longer
  duplicates command-bar export actions, and DSTV is a full-height source-ordered table without
  the former Search or Line Information surfaces.
- The command-bar Faces dropdown sits between Reset View and Render Mode. It and the viewport
  right-click Faces menu dispatch the same Top, Bottom, Left, Right, Front, and Back commands, so
  target/zoom preservation and camera behavior have one implementation.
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
- Validated `I`, `U`, and `M` fallback recovery keeps individually resolvable through holes in the
  physical solid independently of Overlay visibility. Unsupported work remains blocked and
  source-linked.

## Latest verified installer

The most recently verified installer remains the beta.6 development/test package built from the
earlier beta.6 source state. It passed a clean warning-as-error Release build, 665/665 local tests,
source and published startup smokes, payload/legal/hash validation, and a disposable Inno
install/start/uninstall smoke. Its exact evidence is in
[`validation/2026-08-05-beta6-remote-reconciliation-installer-validation.md`](validation/2026-08-05-beta6-remote-reconciliation-installer-validation.md).

That package remains useful for the current testing program, but it does not contain the
2026-08-11 source integration. A new installer must be built and smoke-tested before distributing
these changes as a package. Neither package is a publication release candidate under
[`../RELEASE_POLICY.md`](../RELEASE_POLICY.md).

## Open gates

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
- Save real PNG, JPEG, and BMP screenshots; verify their encoders, signatures, dimensions,
  persisted defaults, token expansion, suffix enforcement, and replacement-confirmation flow.
- Repeat the overlay-off and overlay-on I/U/M visual checks in all four surface modes on target
  OpenGL drivers. The automated mesh/overlay tests remain authoritative for code-level geometry,
  but no framebuffer golden-image harness exists.
- Build and run the self-contained installer pipeline for the exact source chosen for the next
  test package; repeat payload, legal, hash, install/start/uninstall, and offline-machine checks.
- Continue independent STL/STEP consumer checks after any geometry, topology, serializer, or
  exchange-metadata change.
- Repeat connected dependency auditing and all publication-policy gates against the exact source
  and artifact set selected for publication.

No dated evidence file should be called "live." Update this page when the current baseline,
verified package, or open publication gates change.
