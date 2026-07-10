# Codex execution plan

## Operating instructions

This is an implementation sequence for a Codex agent in the live development environment. It is intentionally staged because the current tree contains extensive in-progress work and the geometry builder is large and tightly coupled.

At every stage:

- inspect and preserve the existing dirty worktree;
- state assumptions before changing semantics;
- add a failing regression first for each reported defect;
- make narrow commits by behavior, without drive-by formatting or unrelated cleanup;
- run the smallest relevant tests, then the full clean Release gate;
- record exact fixtures, options, validation reports, and before/after timings;
- stop when a gate fails rather than weakening the test or hiding the diagnostic.

Do not push, publish, rewrite history, discard changes, or open a PR unless separately authorized.

## Work package 0 — preserve and reproduce

### Actions

1. Capture `git status --short`, `git diff --stat`, HEAD, submodule state, SDK info, package state, and file hashes for named fixtures.
2. Create a safe implementation branch/snapshot without resetting the user's changes.
3. Remove build outputs from the *build inputs* but do not delete user artifacts without approval.
4. Run fresh restore, Debug and Release builds, full tests, and the existing smoke workflow on the current snapshot.
5. Reproduce:
   - HEB top/bottom-hole artifact;
   - Frame_35/DSTV_Angle unrelated-line artifact;
   - TopPlate/countersink behavior;
   - partial-depth preparation cross-section;
   - zoom at 63.5 and 9740.9 mm;
   - STEP import failure/wire behavior;
   - inline export with no/invalid/fallback part.
6. Archive logs, screenshots, geometry statistics, and current exported files as `baseline`, tied to commit/content hashes.

### Stop gate

Do not begin refactoring until current build/test status and the reproduction matrix are documented. If the current tree does not build, isolate pre-existing failures from audit work.

## Work package 1 — introduce truth/status contracts

### Actions

- Add immutable `SourceSnapshot` and ensure raw inspector/parser consume the same bytes.
- Add structured diagnostics with source spans and blocking severity.
- Add semantic completeness and geometry fidelity states.
- Add operation-accounting records.
- Add `GeometryValidationReport` interface and a minimal mesh validator.
- Centralize import/export command eligibility; disable every export route on incomplete/fallback/unvalidated data.
- Display persistent status and diagnostic details before changing geometry behavior.

### Candidate files/components

- `Core/Domain/DstvModel.cs` or new narrowly scoped domain files
- `Core/Parsing/*`
- `Core/Geometry/BuildMesh.cs`
- `UI/Forms/MainForm.Import.cs`, `.Commands.cs`, `.Rendering.cs`
- diagnostics panel/control and tests

### Stop gate

Every existing fixture has a visible status. A deliberately unsupported or fallback build cannot invoke certified export from any UI route. Raw lines and parsed data share one hash.

## Work package 2 — lossless DSTV lexer and semantics

### Actions

- Add lexical records that retain raw field, attached qualifier/code, numeric value, and source columns.
- Transcribe authoritative BO/AK/IK grammar from the supplied standard.
- Implement named dialect adapters rather than token-index exceptions.
- Add typed face frames and coordinate-reference normalization.
- Add typed operations and exact line/arc contour edges.
- Implement deterministic compound BO grouping with ambiguity diagnostics.
- Preserve notch `t/w`, signed Phi, both preparation pairs, and source ownership.
- Convert manufacturing-domain numbers to `double`.

### Tests first

Use the table in `02_DSTV_SEMANTIC_MODEL_AND_PARSER.md`, including exact standard rows and negative grouping cases.

### Stop gate

No manufacturing-relevant suffix or lexeme is lost. All supported operations have normalized face/local/world placement and source provenance. Geometry still may use the old adapter, but it consumes an explicit compatibility translation from the typed model.

## Work package 3 — canonical topology foundation

### Actions

- Define immutable indexed mesh/topology contracts with one index authority.
- Add stable feature/face/edge IDs and provenance.
- Create `GeometryToleranceContext` and remove new magic tolerances from feature code.
- Add validators for finite data, degeneracy, duplicate faces, closure, incidence, winding, components, bounds, and volume.
- Separate canonical double geometry from GPU float buffers.
- Define `FaceFrame.MaterialRegion` and local thickness queries.
- Implement cache keys using source hash + semantic version + geometry algorithm version + options.

### Architecture decision record

Time-box the self-contained topology versus CAD-kernel spike. Evaluate the exact criteria in `03` and `05`; record the decision. Keep any native dependency behind an adapter.

### Stop gate

Synthetic closed solids pass all topology validators. A deliberately corrupt mesh fails with actionable diagnostics. Display tessellation settings cannot change the semantic model or export eligibility.

## Work package 4 — reference `B` solid

### Actions

- Port B stock/AK/IK extrusion to the canonical topology path.
- Apply through/blind/slot features with shared opening/wall/exit topology.
- Implement explicit compound countersink/counterbore stages.
- Apply and close SC according to documented semantics.
- Emit semantic edges directly from topology.
- Compare with all B fixtures and retain old path behind a feature flag.

### Stop gate

All certified B operations are accounted for, dimensional sections pass, geometry is closed/manifold, and render manufacturing lines all have owners. Build exceptions cannot return a certified fallback.

## Work package 5 — I profile and reported flange holes

### Actions

- Build one closed I section with distinct web/flange dimensions and root radii when defined.
- Certify face frames for web/top/bottom/back surfaces.
- Apply AK/IK/BO/SC on supported faces.
- Eliminate the directional sample-culling path for canonical I.
- Render only owned feature/topological edges.

### Required fixtures

- `3__D1__I_HEB400__L2000.nc1`
- `0008-SE0008__DNA__I_S12X31-8__L943p7.nc1`
- `DSTV_Beam__DNA__I_UC152-4-152-4-6-35__L304p8.nc1`

### Stop gate

Top/bottom flange section tests and operation accounting are exact; web/opposite material is unchanged; zero unrelated manufacturing lines; reference performance budget met.

## Work package 6 — L profile and reported angle holes

### Actions

- Build one closed L section with independently correct dimensions.
- Apply BO and all fixture IK/AK operations to both legs.
- Cover heel/toe and near-boundary operations.
- Add full-segment negative overlay tests using the logged long artifacts.

### Required fixtures

- `DSTV_Angle__DNA__L_L38-1-38-1-3-18__L304p8.nc1`
- `Frame_35__DNA__L_L50-50-7-8__L4301p89.nc1`

### Stop gate

All source operations change the solid or block explicitly, all expected loops are owned/closed, and no unowned line intersects the feature zones.

## Work package 7 — remaining profiles

### Actions

- Add U, M, T, and other intended codes one at a time.
- Respect independent wall/flange/web dimensions and internal voids.
- Resolve RU/RO semantics against the authoritative standard before implementation.
- Delete duplicate/degenerate legacy primitive behavior only when the new profile is certified.
- Update the machine-readable support matrix with each profile.

### Stop gate

No supported profile uses overlapping display quads as certified geometry. Unknown and not-yet-certified codes are explicit preview/unsupported states, never empty success.

## Work package 8 — partial-depth preparations and complex contours

### Actions

- Confirm normative meaning of signed Phi, first/second pair, Y, and notch lines with diagrams/golden records.
- Implement surface, transition-depth, land, and opposite-preparation topology.
- Handle adjacent prepared edges, concave contours, arcs, and self-intersection/feature collapse.
- Apply preparations to AK and IK on all certified faces.
- Produce analytic section reports.

### Stop gate

Every case in the preparation table in `06` passes at exact section planes. No code takes `abs(Phi)` to decide semantics, and a mid-depth preparation cannot become a full-thickness slope.

## Work package 9 — semantic rendering cleanup

### Actions

- Render profile, machining, preparation, marking, and diagnostic edges as separate owned layers.
- Use depth testing for visibility, not adjacency inference for identity.
- Move triangle edges to an opt-in developer layer.
- Remove contour support/candidate and suppression heuristics from certified paths.
- Retain old renderer only for clearly marked preview profiles during migration.

### Stop gate

For certified paths, every manufacturing line has feature/topological ownership and remains semantically identical across tessellation quality changes.

## Work package 10 — camera and view controls

### Actions

- Extract pure `CameraController` mathematics.
- Fit bounds on load/reset, use exponential full-delta zoom, dynamic limits and clip planes.
- unify pan into world-space target movement.
- make canonical orientations pole-safe.
- correct cube viewport/picking/click semantics and status labels.
- ensure camera actions never dirty geometry.

### Stop gate

All tests in `04` pass for fixture scale range, aspect/DPI matrix, exact top/bottom, high-resolution wheel deltas, and cube clicks.

## Work package 11 — certified STL

### Actions

- Implement shared export snapshot/preflight/report.
- Write invariant deterministic ASCII and production binary STL.
- Validate topology/winding/dimensions before and after write.
- use atomic replacement, progress, and cancellation.
- run locale, corruption, and independent read-back tests.

### Stop gate

STL is enabled only for certified capability-matrix cells. Independent import preserves bounds, volume, topology, and selected dimensions within stated tessellation tolerance.

## Work package 12 — STEP decision and implementation

### Actions

- Disable or label the current curve-set writer as experimental; do not incrementally bless it.
- Finalize ADR: schema and analytic B-rep versus tessellated reference representation, self-built versus kernel adapter.
- Implement complete product/context/units/root shape/topology from the canonical solid.
- Add strict Part 21/schema validation, independent shape check, NIST analysis where applicable, and target-CAD round trips.

### Stop gate

One valid rooted solid with correct millimetre units opens without repair in the agreed interoperability matrix, retains promised analytic geometry, and passes dimensional/operation checks. Only then call the command “STEP Export.”

## Work package 13 — production UI and release

### Actions

- Complete persistent diagnostics and cross-navigation.
- make heavy work asynchronous/cancellable with progress and stale-result protection.
- correct Parts List, settings atomicity, import consistency, accessibility, high DPI, and error boundaries.
- update help from the capability model.
- clean/pin/lock CI; add analyzers, dependency/license audits, release packaging, SBOM, provenance, checksums, and clean-VM smoke tests.
- review/sanitize fixture provenance and project data.
- complete README, CONTRIBUTING, SECURITY, code of conduct, third-party notices, changelog/release policy, architecture/ADRs.

### Stop gate

Every item in `10_ACCEPTANCE_CHECKLIST.md` required for the chosen release label is checked with evidence tied to a clean commit.

## Suggested commit boundaries

Prefer small reviewable commits such as:

1. `test: lock DSTV grammar and reported geometry regressions`
2. `feat: preserve lossless source tokens and diagnostics`
3. `feat: normalize features through profile face frames`
4. `feat: add geometry status operation accounting and validator`
5. `feat: build canonical B solid and semantic edges`
6. `feat: model compound bores and exact depth stages`
7. `feat: build canonical I profile and flange operations`
8. `feat: build canonical L profile and face contours`
9. `feat: implement layered signed edge preparations`
10. `feat: add bounds-aware camera controller`
11. `feat: certify STL with preflight and round trip`
12. `feat: add validated STEP representation`
13. `chore: add release and open-source production gates`

Adjust to the existing branch history; do not squash unrelated user changes into these commits.

## Anti-patterns to reject in review

- one more AABB/length threshold to hide triangle edges;
- increasing subdivision until holes look round;
- triangle-count assertions as proof of machining;
- treating an ideal overlay circle as proof that the solid contains a hole;
- silently assuming missing suffix semantics or grouping near-coaxial rows;
- taking absolute preparation angle without normative justification;
- exporting fallback geometry after a warning;
- calling polylines a STEP shell;
- validating an exporter only with its own reader;
- raising the fixed far plane or zoom cap without using bounds;
- modifying tests to accept current output instead of recording manufacturing truth.

## Final handoff report expected from Codex

For every completed work package, return:

- exact files and behavior changed;
- fixtures and new tests;
- commands and results from clean build/test/validation;
- before/after dimensions, topology, timings, and screenshots where relevant;
- capability-matrix cells promoted or still blocked;
- architecture decisions and unresolved standard questions;
- remaining risks, without claiming production readiness prematurely.
