# Current project status

Last updated: 2026-08-11

This page is the short current-state entry point. Dated records under `validation/` preserve the
evidence for individual runs, while `audits/2026-07-09/` is historical planning input.

## Active stabilization direction

The active phase is consolidation, bug removal, responsiveness, accessibility, and fit-and-finish,
not a wholesale UI redesign. The current [`DESIGN_CONTRACT.md`](DESIGN_CONTRACT.md) behavior,
checked-in implementation, and green regression evidence are the baseline. Stale branches, dated
audits, older screenshots, and remote variants are evidence to review selectively, not current
implementation instructions. Port useful changes incrementally and prove that protected behavior
still passes before integration.

## Current source baseline

- GitHub `origin/main` was fetched and fast-forwarded to
  `0cfaaf9608de99b15961b45e6e08b9a9418b5192` on 2026-08-11. That history includes the
  non-plate through-hole recovery through merge commit
  `cd665d49f6e487947265a579a1c8f99571f4dc9b`.
- The conservatively reviewed local integration is commit
  `627186d1528b29f0f4884ce14700cd544f0fe6ab` on
  `agent/review-remote-20260811`. It retains the remote viewport/export additions while repairing
  the interaction and disclosure regressions found during review.
- The current verified Workspace Parts selection/display-issue source candidate is commit
  `c788ec44b8cafbd331112db2d7633d9d793c8075` on
  `agent/ui-polish-english-dstv-icons`. It retains every preceding rendering, geometry, inspector,
  Settings, Help, and panel-control fix while adding compact evidence-backed row status,
  display-independent Ctrl/Shift action groups, shared ribbon/context batch commands, responsive
  issue/modal presentation, a measured Faces caret, active-ledger removal, immutable
  provenance/cancellation hardening for single and group preview exports, full native mouse-up
  group preservation, and a quiet final-presentation issue projection that leaves technical
  export evidence intact.
- The active product and interaction requirements are in
  [`DESIGN_CONTRACT.md`](DESIGN_CONTRACT.md); the current architecture is in
  [`FOUNDATION.md`](FOUNDATION.md) and the accepted [ADRs](architecture/README.md).
- Project code is Apache-2.0. Dependency notices and release-payload legal files remain governed
  by `THIRD_PARTY_NOTICES.md` and `ASSET_PROVENANCE.md`.

## Latest verified source candidate

The Workspace Parts selection/display-issue candidate passed the connected canonical Release
pipeline with the .NET 8.0.422 SDK, locked restore, NuGet vulnerability audit, zero-warning build,
**901/901** tests, a five-second application startup, and verified process cleanup. Its final
selection/display-projection/overlay-ledger/export/Help/documentation focus passed **146/146**
before the full gate. An independent review and re-review found and then confirmed the correction
of broad non-visual warnings, overlay-versus-solid accounting, and lifecycle wording seams.

Exact commits, review findings, commands, run directories, summary hashes, CI evidence, and open
manual checks are recorded in
[`validation/2026-08-11-workspace-selection-display-issue-refinement-validation.md`](validation/2026-08-11-workspace-selection-display-issue-refinement-validation.md).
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
- Exercise every Workspace Parts glyph and a real source-linked blocker; verify Ctrl/Shift/
  Ctrl-drag groups while scrolling, right-click inside/outside the group, Menu/Shift+F10 access,
  and single/group Remove, Reprocess, STL, and STEP without viewport selection changes. During
  pre-rendering remove some and then all tracked rows and confirm footer totals never count or
  resurrect intentionally cancelled work.
- At the supported font/density/DPI/theme matrix, confirm the measured Faces caret never overlaps,
  persistent pane arrows remain centered in None/Small/Large, and Clear All, export, and View
  Blockers buttons never clip. Batch-export mixed eligible/blocked parts and verify per-item
  summaries, non-colliding disclosure names, cancellation, and stale-source rejection.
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
