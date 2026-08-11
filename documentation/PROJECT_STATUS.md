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
- The current workspace-redesign source candidate is commit
  `53b91ed86f4b24d964943842cc14f8cbac272eb6` on
  `agent/workspace-panel-redesign`. It is based on the reviewed integration and adds the
  full-height Workspace Parts surface, persistent true-hide L/R panels, and shared ribbon/context
  face navigation without changing processing, rendering, or export ownership.
- The active product and interaction requirements are in
  [`DESIGN_CONTRACT.md`](DESIGN_CONTRACT.md); the current architecture is in
  [`FOUNDATION.md`](FOUNDATION.md) and the accepted [ADRs](architecture/README.md).
- Project code is Apache-2.0. Dependency notices and release-payload legal files remain governed
  by `THIRD_PARTY_NOTICES.md` and `ASSET_PROVENANCE.md`.

## Latest verified source candidate

The workspace-redesign candidate passed the connected canonical Release pipeline with the .NET
8.0.422 SDK, locked restore, NuGet vulnerability audit, zero-warning build, 784/784 tests, a
five-second application startup, and verified process cleanup. Its combined workspace, Faces,
command-bar, responsive-layout, Settings, Help, and documentation focus passed 188/188 before the
full gate; an independent final review found no remaining code or documentation blocker.

Exact commits, review findings, commands, run directories, summary hashes, CI evidence, and open
manual checks are recorded in
[`validation/2026-08-11-workspace-panel-face-navigation-validation.md`](validation/2026-08-11-workspace-panel-face-navigation-validation.md).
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
  Checked L/R utilities immediately before Help fully hide or restore Workspace Parts and the
  two-tab Header Info/DSTV inspector, including persisted visibility and last useful expanded
  widths. The inspector no longer duplicates command-bar export actions.
- The command-bar Faces dropdown sits between Reset View and Render Mode. It and the viewport
  right-click Faces menu dispatch the same Top, Bottom, Left, Right, Front, and Back commands, so
  target/zoom preservation and camera behavior have one implementation.
- Settings includes persisted PNG/JPEG/BMP screenshot defaults and finite screenshot/STL/STEP
  naming presets using source, date/time, and NC1 header fields. It retains a normal resizable
  frame and scrollable tabs across supported font, density, and DPI transitions.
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
- Exercise all four L/R visibility combinations, drag/hide/restore both widths, restart while
  each panel is hidden, and confirm selection, retained geometry, background progress, camera,
  responsive command placement, and ribbon export commands remain unchanged. Compare all six
  ribbon Faces choices with their viewport right-click equivalents.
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
