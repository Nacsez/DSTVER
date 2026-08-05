# QA Audit Implementation Status

Last updated: 2026-08-05

This is the live gate ledger for the QA migration. A capability remains blocked until
all evidence in its gate is green; code presence alone is not certification.

## Gate summary

| Phase | State | Evidence completed | Gate still open |
| --- | --- | --- | --- |
| 0. Preserve and baseline | Passed | External restoration archive and hashes; curated checkpoint; local integration branch; pinned .NET 8.0.422; locked packages; immutable CI actions; bounded runner; connected NuGet audit; zero-warning Release build; failure-evidence self-test | Candidate commit and publication archive remain release-process actions |
| 1. Truth, state, safety | Passed | Immutable source contract and single-snapshot parser/UI flow; structured diagnostics/lifecycle/accounting; conservative capability matrix; centralized UI routes; topology-gated beta display exports; persistent viewport/status/project-tree badge; all 84 local fixtures explicitly characterized | Canonical/authoritative capability promotion remains separately gated |
| 2. Semantics and topology | In progress | Lossless lexer/parser modes and named dialect attribution; typed hole/contour source semantics; every manufacturing row typed or source-linked blocked; double immutable topology, stable IDs/provenance, 0.05 mm tolerance context, corruption validator, managed-kernel ADR | Profile-specific face frames and canonical topology consumers are not connected; unsupported standard diagrams remain blocking |
| 3. Canonical B | In progress | Managed canonical B stock plus a narrow rectangular line-only AK subset; deterministic identity, topology validation, owned edges, and display routing; physical staged TopPlate countersink in the validated display-solid path with real-fixture topology and consumer evidence | Remaining canonical BO/IK/SC/preparation cells, broader fixture dimensions, and canonical performance evidence |
| 4. I/L and semantic presentation | In progress | Topology-faithful I-section display solid; face-integrated BO/AK/IK paths; bounded semantic contours; separate geometry/text marking layers; lightweight inspection/orientation shaders; runtime help table generated from the capability registry | Exact I-section root radii, depth-lofted preparations, closed canonical I/L operations, and remaining face-frame ownership |
| 5. Camera/STL/release | In progress | Bounds-aware camera; one Reset View; four surface modes independent from contour Overlays and invariant markings; scroll-stable Parts List range selection; selection-independent keyed detailed processing and CPU render packing; nominal-first display; per-loaded-part retained results plus bounded secondary LRU; topology-gated Validated STL and Faceted STEP as reasonable display/visualization approximations; current FreeCAD/CuraEngine evidence; atomic settings/export writes; ancestry-preserving beta.6 offline installer smoke | Manual GL/DPI/font/batch-interaction matrix, resolved Cura printer-profile/layer review, accessibility, connected dependency audit, signing, and publication sign-off |

## Current release-candidate evidence

- Integration branch: `reconcile/remote-main-20260805`; beta.6 package source is clean commit
  `d4294a8292a9859a3c08d25506a50cbaf37adea5` after ancestry-only merge `d454219`.
- Beta.6 release evidence:
  `artifacts/release/DSTVER-0.1.0-beta.6-win-x64-20260805-022726-896/`; pinned .NET 8.0.422,
  locked offline restore, zero-warning/zero-error build, 586/586 redistributable tests,
  source and self-contained startup smokes, a 534-file payload/legal/Help/icon gate, and
  disposable Inno install/start/uninstall with registry/Start Menu cleanup. The separate final
  local-fixture slice passed 79/79 and the focused reconciliation gate passed 163/163.
  NuGet auditing was intentionally skipped under the isolated-network boundary, so the candidate
  records the documented offline-audit exception and is not publication evidence. Exact package
  hashes and manual gates are in
  `documentation/validation/2026-08-05-beta6-remote-reconciliation-installer-validation.md`.
- Connected Release evidence:
  `artifacts/validation/20260725-112726-075-p12192-d67cfe79/`; pinned .NET 8.0.422,
  connected NuGet audit enabled, locked restore, zero-warning/zero-error build, 403/403 tests,
  5.06-second startup smoke, and 173.49-second bounded total.
- Validation-runner failure evidence passed for both a missing SDK and a native process-start
  exception:
  `%TEMP%\DSTVER-validation-runner-selftest\20260725-113100-657-p26852-12ef0e10\self-test-summary.json`.
- `glControl_Paint` no longer performs detailed geometry construction. A keyed single-lane
  worker performs exact/canonical build, validation, and CPU render-buffer packing without
  following tree selection; the UI thread only creates and uploads OpenGL objects. A selected
  queued part has an independent nominal-preview path, successful detail remains retained by
  loaded node and source/options identity, and a 64-entry/768 MiB secondary LRU deduplicates
  compatible builds. Revision, workspace, reload, and batch generations reject stale
  publication and keep footer progress correct across overlapping imports.
- Opt-in file diagnostics work in Release with `DSTVER_OVERLAY_DEBUG=1`; geometry timings,
  cancellation, cache hits/evictions, stale publication, CPU packing, mesh counts, and GL upload
  duration use the same file-backed diagnostic stream.
- Translucent Blue, Light Grey, Colored Faces, and Metal Material are orthogonal surface modes.
  Overlays independently gates yellow/blue contour evidence, while geometry and text markings
  remain visible in all eight state combinations. Their GL passes retain separate theme-aware
  colors and grazing-angle depth bias.
- Current consumer artifacts:
  `20260725-export-consumers-r5`, `20260725-heb400-consumers-r9`, and
  `20260725-topplate-countersink-consumers-r1`. FreeCAD recognizes their STEP/STL outputs as
  closed solids. The TopPlate STEP independently retains the 57.15 mm entry radius, 50.8 mm
  shoulder/core radius, and 50.8 mm exit radius. CuraEngine completes ingestion and layer
  preparation without a repair/non-manifold diagnostic; its bare generic profile does not
  establish a printer-specific G-code pass.
- The validated STL and faceted STEP routes carry
  `REASONABLE APPROXIMATION FOR DISPLAY AND VISUALIZATION`, exclude overlays and unapplied
  operations, reconcile operation accounting, and atomically preserve an older destination on
  failure.

## Historical progression evidence

The following entries retain the dated path from the July 9–10 migration. They explain how the
current design was reached; they are not the latest release totals or UI/performance baseline.

- Safe-preview/rendering restoration checkpoint: `4a78bad`; initial explicit preview-export
  service checkpoint: `44f1270`.
- Release solution build: zero warnings, zero errors.
- Redistributable Release suite (`FixtureSource!=Local`): 154/154 passed.
- Focused status plus export-safety suite: 50/50 passed.
- Local parser compatibility suite: 10/10 passed.
- Local all-fixture lifecycle characterization: 84/84 fixture files traversed in one green test; exact source hashes match and every manufacturing data row has a unique accounting record.
- Camera/status/settings focused regression: 101/101 passed after viewport integration.
- STL/topology/export-safety focused regression: 44/44 passed.
- Redistributable Release suite after camera and STL integration: 180/180 passed.
- Redistributable Release suite after the X-Ray/overlay/status restoration: 234/234 passed.
- Historical full Release suite after local-surface anchoring, marking-domain clipping,
  preview-export UI integration, and status clarification: 314/314 passed in 2.27 minutes.
  Its provenance-safe `FixtureSource!=Local` slice passed 247/247.
- All 84 authorized fixtures completed that bounded normal safe-preview path with zero
  exceptions, 53.8 ms maximum build time, and 4.98 ms average build time.
- Exact face-plane regressions prove HEB400 front BO overlays at X `+6.75/-6.75`; synthetic partial-depth I-web overlays resolve to `+5/+2` and `-5/-2`, and an oversized slot beside a flange junction remains on `+5/-5`, rather than selecting stock-wide extrema.
- Frame 26/28/37 KO construction geometry is clipped to its irregular AK material domain. HSS and member-length I-section marking tests prove every expected overlay stays on its requested semantic face. Across all 84 fixtures, marking overlays remain within mapped material bounds apart from the deliberate 0.2 mm display lift; contour overlays remain within stock bounds.
- Representative Preview STL writes passed for HEB400, Frame 26, and HSS `6-B1`; Experimental Wire STEP passed for HEB400. Output is deterministic, hashed, atomic, and identified as an approximate display/visualization model.
- All 84 authorized local fixtures were parsed and built with the restored bounded-overlay
  policy. An earlier post-restoration geometry run totaled 495.0 ms with an 82.1 ms maximum
  and a 1,871-triangle maximum mesh; the later July 10 timing is recorded above. Each mapped
  BO descriptor is generated independently, so one hole cannot suppress another hole's
  preview contour.
- The former HEB legacy preview expanded to about 357,140 triangles and blocked the UI for
  tens of seconds. A historical live X-Ray check reported 36 stock triangles, 22 bounded BO
  contour polylines and 2,208 uploaded line vertices without the subdivision freeze. Its
  former secondary fidelity label has since been retired from the processing-state UI.
- Bulk import leaves unselected nodes `NOT PROCESSED`; each selected or pre-rendered node
  transitions through `PROCESSING` to `PROCESSED` or `PROCESSING ERROR`. Fidelity,
  unsupported-operation, and source-validity details remain in diagnostics and export gates
  instead of becoming additional project-tree states.
- `Reload & Reprocess` (`Ctrl+Shift+R`) recaptures disk bytes and forces a rebuild while preserving the prior snapshot on I/O failure.
- Bounded hidden-window Release startup evidence: `artifacts/validation/20260709-213548/summary.json`; locked restore/build passed and the application remained alive for the five-second smoke window.
- The topology-gated beta routes write STL and faceted STEP from usable processed display
  geometry. Both buttons are live in the HEB400 UI check and every output is labeled
  `REASONABLE APPROXIMATION FOR DISPLAY AND VISUALIZATION`; overlays and unapplied operations
  are excluded.
- Capability policy contains zero `Certified` cells. `B`, `I`, `L`, and generic `R`
  are `NotYetImplemented`; legacy profiles are preview-only; `RU`/`RO` carry an
  explicit unresolved normative-mapping diagnostic.
- The STL service can atomically produce and internally read back deterministic candidate
  files, but `IsReleaseCertified` and `CertificationGatePassed` remain false until a
  separately pinned reader and per-feature dimension validation are integrated.
- `PROCESSED` reports usable pipeline completion without a second fidelity label. Reprocessing
  unchanged bytes is deterministic; source-linked limitations remain available in diagnostics
  and do not change merely because a rebuild was requested.
- GL render state is reset per frame. X-Ray explicitly accepts equal-depth fragments from its depth pre-pass and uses a stronger diagnostic through-model overlay; normal solid modes retain muted hidden lines. Legacy modified-dense-triangle feature inference is absent from the normal safe-preview path.

## Certification rule

Only the integration lead promotes a capability cell, and only in the same reviewed
series that records its source/fixture hashes, operation coverage, topology validation,
dimensional results, consumer round trip, timing, and regression evidence. Screenshots,
non-empty meshes, and triangle-count changes are never sufficient evidence.
