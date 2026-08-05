# DSTV Documentation

Last updated: 2026-08-05

This folder is the implementation-focused reference for DSTVER's DSTV/NC1 behavior.

- `documentation/FOUNDATION.md`: architecture, data flow, and code-backed behavior contracts.
- `documentation/DSTV_HEADER_26_LINE_MAP.md`: complete mapping of the 26 DSTV header lines to `Headerizer` fields.
- `documentation/DSTV_PROFILE_CODES.md`: profile code reference, current renderer behavior, and sample coverage.
- `documentation/DSTV_MATRIX_BLOCK_CODES.md`: matrix/block code reference with parse-vs-geometry status.
- `documentation/SOURCES.md`: external and internal references used for research.
- `documentation/BUILD_VALIDATION.md`: pinned, bounded build/test/startup validation and evidence policy.
- `documentation/UI_VALIDATION_CHECKLIST.md`: Light/Dark/System/High Contrast and DPI/font/density UI review matrix.
- `documentation/ASSET_PROVENANCE.md`: ownership, reviewed hashes, dimensions, and change gate
  for application and command icon assets.
- `documentation/RELEASE_PACKAGING.md`: offline installer, release workflow, package evidence,
  and install/uninstall validation.
- `documentation/validation/2026-08-03-beta2-installer-validation.md`: exact beta.2 source,
  command, checksums, test count, payload gates, and disposable install/uninstall result.
- `documentation/validation/2026-08-03-beta3-regression-installer-validation.md`: exact beta.3
  regression scope, source, checksums, version gate, and disposable install/uninstall result.
- `documentation/validation/2026-08-04-beta4-responsive-processing-installer-validation.md`:
  exact beta.4 responsive-layout and background-processing scope, source, test totals,
  checksums, payload gates, and disposable install/uninstall result.
- `documentation/validation/2026-08-05-local-regression-recovery.md`: local-only history
  divergence evidence, selectively recovered contour/text/Help contracts, exact regression
  fixtures, validation runs, and the deliberate remote-isolation boundary.
- `documentation/validation/2026-08-05-beta5-render-parts-installer-validation.md`: exact
  beta.5 source, recovered render/Overlay contract, scroll-aware Parts List evidence, full test
  totals, package hashes, payload gates, and disposable install/start/uninstall result.
- `documentation/validation/2026-08-05-beta6-remote-reconciliation-installer-validation.md`:
  divergent-history provenance and dispositions, protected local contracts, beta.6 source and
  package hashes, full/local/redistributable test totals, and installer smoke evidence.
- `documentation/architecture/`: architecture decisions for the canonical solid engine,
  topology-gated beta exchange, responsive exact-geometry presentation,
  selection-independent multi-part processing, orthogonal surface/contour/marking state, and
  the selective ancestry-preserving reconciliation of divergent remote work in ADR-0006.
- `documentation/validation/`: connected Release evidence, independent export-consumer
  checks, and the public-beta manual release checklist.
- `documentation/audits/2026-07-09/`: QA audit, acceptance checklist, implementation decisions, and evidence index.
  `IMPLEMENTATION_STATUS.md` in that directory is the live phase-gate ledger.
- `documentation/references/dstv_nc_eng.pdf`: canonical local mirror of the DSTV NC1 standard (authoritative).
- `documentation/references/dstv_nc_eng_extract.txt`: searchable text extraction of the same standard (helper only).

Cross-workflow policy:
- `WORKFLOW_DSTV_SOURCE_OF_TRUTH.md` (workspace root) defines required usage of these references for all agentic workflows.
