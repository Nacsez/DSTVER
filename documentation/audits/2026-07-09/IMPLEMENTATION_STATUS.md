# QA Audit Implementation Status

Last updated: 2026-07-09

This is the live gate ledger for the QA migration. A capability remains blocked until
all evidence in its gate is green; code presence alone is not certification.

## Gate summary

| Phase | State | Evidence completed | Gate still open |
| --- | --- | --- | --- |
| 0. Preserve and baseline | Passed with one external check pending | External restoration archive and hashes; curated checkpoint; local integration branch; pinned .NET 8.0.422; locked packages; immutable CI actions; zero-warning Debug/Release-capable build; bounded runner; expensive HEB test characterized | Online advisory-service vulnerability query must run when network access is available |
| 1. Truth, state, safety | Passed | Immutable source contract and single-snapshot parser/UI flow; structured diagnostics/lifecycle/accounting; fail-closed document status; conservative capability matrix; centralized UI export route; STEP disabled; persistent viewport/status/project-tree badge; all 84 local fixtures explicitly characterized and export-blocked | Later phases may promote states only through their own gates |
| 2. Semantics and topology | In progress | Lossless lexer/parser modes and named dialect attribution; typed hole/contour source semantics; every manufacturing row typed or source-linked blocked; double immutable topology, stable IDs/provenance, 0.05 mm tolerance context, corruption validator, managed-kernel ADR | Profile-specific face frames and canonical topology consumers are not connected; unsupported standard diagrams remain blocking |
| 3. Canonical B | Not started | Legacy B is retained as preview characterization only | Closed canonical B topology, preparations, operation coverage, dimensions, performance |
| 4. I/L and semantic presentation | Not started | Initial matrix contains zero certified cells | Closed canonical I/L, owned manufacturing edge layers, generated support table |
| 5. Camera/STL/release | In progress | Bounds-aware camera controller integrated into the viewport; deterministic ASCII/binary STL candidate pipeline with preflight, progress/cancellation, pre-commit internal read-back, atomic replacement, and output hash | Live GL/DPI interaction evidence; separately pinned STL reader; independent per-feature dimensions; background UI integration, accessibility, governance, and packaging remain |

## Current integration evidence

- Integration branch: `audit/2026-07-09-integration` (local only).
- Current source/safety integration through commit `fe5fe3e`.
- Release solution build: zero warnings, zero errors.
- Redistributable Release suite (`FixtureSource!=Local`): 154/154 passed.
- Focused status plus export-safety suite: 50/50 passed.
- Local parser compatibility suite: 10/10 passed.
- Local all-fixture lifecycle characterization: 84/84 fixture files traversed in one green test; exact source hashes match and every manufacturing data row has a unique accounting record.
- Camera/status/settings focused regression: 101/101 passed after viewport integration.
- STL/topology/export-safety focused regression: 44/44 passed.
- Redistributable Release suite after camera and STL integration: 180/180 passed.
- Bounded hidden-window Release startup evidence: `artifacts/validation/20260709-213548/summary.json`; locked restore/build passed and the application remained alive for the five-second smoke window.
- No UI export route opens a destination picker or writes a file without certified
  canonical evidence. At this stage all export is intentionally blocked.
- Capability policy contains zero `Certified` cells. `B`, `I`, `L`, and generic `R`
  are `NotYetImplemented`; legacy profiles are preview-only; `RU`/`RO` carry an
  explicit unresolved normative-mapping diagnostic.
- The STL service can atomically produce and internally read back deterministic candidate
  files, but `IsReleaseCertified` and `CertificationGatePassed` remain false until a
  separately pinned reader and per-feature dimension validation are integrated.

## Certification rule

Only the integration lead promotes a capability cell, and only in the same reviewed
series that records its source/fixture hashes, operation coverage, topology validation,
dimensional results, consumer round trip, timing, and regression evidence. Screenshots,
non-empty meshes, and triangle-count changes are never sufficient evidence.
