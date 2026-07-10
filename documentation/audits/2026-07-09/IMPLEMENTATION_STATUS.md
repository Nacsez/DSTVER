# QA Audit Implementation Status

Last updated: 2026-07-10

This is the live gate ledger for the QA migration. A capability remains blocked until
all evidence in its gate is green; code presence alone is not certification.

## Gate summary

| Phase | State | Evidence completed | Gate still open |
| --- | --- | --- | --- |
| 0. Preserve and baseline | Passed with one external check pending | External restoration archive and hashes; curated checkpoint; local integration branch; pinned .NET 8.0.422; locked packages; immutable CI actions; zero-warning Debug/Release-capable build; bounded runner; expensive HEB test characterized | Online advisory-service vulnerability query must run when network access is available |
| 1. Truth, state, safety | Passed | Immutable source contract and single-snapshot parser/UI flow; structured diagnostics/lifecycle/accounting; fail-closed document status; conservative capability matrix; centralized UI export route; STEP disabled; persistent viewport/status/project-tree badge; all 84 local fixtures explicitly characterized and export-blocked | Later phases may promote states only through their own gates |
| 2. Semantics and topology | In progress | Lossless lexer/parser modes and named dialect attribution; typed hole/contour source semantics; every manufacturing row typed or source-linked blocked; double immutable topology, stable IDs/provenance, 0.05 mm tolerance context, corruption validator, managed-kernel ADR | Profile-specific face frames and canonical topology consumers are not connected; unsupported standard diagrams remain blocking |
| 3. Canonical B | In progress | Managed canonical B stock plus a narrow rectangular line-only AK subset; deterministic identity, topology validation, owned edges, and display routing | BO/IK/SC/preparations, compound features, full fixture/dimensional evidence, and performance gate |
| 4. I/L and semantic presentation | In progress | Normal viewer no longer derives machining lines from the modified dense triangle soup; safe legacy previews use bounded nominal stock, bounded entry/exit/slot/countersink contours, restored B AK/IK/SC boundary sources, and explicit blocking accounting; runtime help table is generated from the capability registry | Closed canonical I/L operations and face frames, fully owned manufacturing layers, HEB/angle analytic regressions |
| 5. Camera/STL/release | In progress | Bounds-aware camera integrated; deterministic STL candidate; atomic/versioned settings; governance documents; direct app launcher; explicit Reload & Reprocess; bounded safe previews remove the observed complex-part freeze; X-Ray and overlay framebuffer behavior revalidated in the live application | CPU work must still move fully outside GL paint; complete GL/DPI matrix; separately pinned STL reader; feature dimensions; accessibility and packaging |

## Current integration evidence

- Integration branch: `audit/2026-07-09-integration` (local only).
- Current safe-preview/rendering restoration is the working series after commit `5725682`.
- Release solution build: zero warnings, zero errors.
- Redistributable Release suite (`FixtureSource!=Local`): 154/154 passed.
- Focused status plus export-safety suite: 50/50 passed.
- Local parser compatibility suite: 10/10 passed.
- Local all-fixture lifecycle characterization: 84/84 fixture files traversed in one green test; exact source hashes match and every manufacturing data row has a unique accounting record.
- Camera/status/settings focused regression: 101/101 passed after viewport integration.
- STL/topology/export-safety focused regression: 44/44 passed.
- Redistributable Release suite after camera and STL integration: 180/180 passed.
- Redistributable Release suite after the X-Ray/overlay/status restoration: 234/234 passed.
- All 84 authorized local fixtures were parsed and built with the restored bounded-overlay policy. The latest geometry CPU run totaled 495.0 ms; the maximum individual build was 82.1 ms and the maximum mesh remained 1,871 triangles. Each mapped BO descriptor is generated independently, so one hole cannot suppress another hole's preview contour.
- The former HEB legacy preview expanded to about 357,140 triangles and blocked the UI for tens of seconds. The live X-Ray check now reports 36 stock triangles, 22 bounded BO contour polylines, 2,208 uploaded line vertices, and an `APPROXIMATE` state without the subdivision freeze.
- Bulk import leaves unselected nodes `NOT PROCESSED`; the selected node transitions through `PROCESSING` to its final state. Incomplete semantics with usable preview geometry report `APPROXIMATE`; `UNSUPPORTED` is reserved for no usable geometry, while malformed semantics remain `INVALID`.
- `Reload & Reprocess` (`Ctrl+Shift+R`) recaptures disk bytes and forces a rebuild while preserving the prior snapshot on I/O failure.
- Bounded hidden-window Release startup evidence: `artifacts/validation/20260709-213548/summary.json`; locked restore/build passed and the application remained alive for the five-second smoke window.
- No UI export route opens a destination picker or writes a file without certified
  canonical evidence. At this stage all export is intentionally blocked.
- Capability policy contains zero `Certified` cells. `B`, `I`, `L`, and generic `R`
  are `NotYetImplemented`; legacy profiles are preview-only; `RU`/`RO` carry an
  explicit unresolved normative-mapping diagnostic.
- The STL service can atomically produce and internally read back deterministic candidate
  files, but `IsReleaseCertified` and `CertificationGatePassed` remain false until a
  separately pinned reader and per-feature dimension validation are integrated.
- GL render state is reset per frame. X-Ray explicitly accepts equal-depth fragments from its depth pre-pass and uses a stronger diagnostic through-model overlay; normal solid modes retain muted hidden lines. Legacy modified-dense-triangle feature inference is absent from the normal safe-preview path.

## Certification rule

Only the integration lead promotes a capability cell, and only in the same reviewed
series that records its source/fixture hashes, operation coverage, topology validation,
dimensional results, consumer round trip, timing, and regression evidence. Screenshots,
non-empty meshes, and triangle-count changes are never sufficient evidence.
