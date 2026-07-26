# Production acceptance checklist

Use this as a release-blocking milestone. Every checked item needs evidence tied to the exact clean commit and build artifact. Mark non-applicable items with an approved rationale; do not silently delete them.

## Repository and baseline

- [ ] User's pre-existing working tree was preserved; no unrelated changes were reset or overwritten.
- [ ] Exact source commit, dirty-state policy, SDK, packages, fixture hashes, OS, GPU, and build options are recorded.
- [ ] Fresh clean Debug and Release builds succeed.
- [ ] Full automated suite passes on the current source, not a stale binary/log.
- [ ] Baseline reproductions for I, L, countersink, partial-depth bevel, camera, STL, and STEP are archived.

## Source and parser

- [ ] Raw inspector, parser, diagnostics, and geometry consume one immutable source snapshot/hash.
- [ ] Manufacturing-relevant raw fields, suffixes, codes, signs, and source spans are preserved.
- [ ] Every standard coordinate-reference qualifier has an authoritative golden test.
- [ ] Canonical grammar and named producer dialects are separated and visibly diagnosed.
- [ ] Header conversion cannot silently turn invalid required dimensions into valid zero values.
- [ ] BO features are typed as through, blind, slot, counterbore/step, countersink, thread/other supported types.
- [ ] Coaxial BO rows form one deterministic compound or produce a blocking ambiguity diagnostic.
- [ ] AK/IK exact line/arc identity, orientation, and closure are validated.
- [ ] Notch information is not misread as an ordinary contour point.
- [ ] Signed Phi, Y, and both preparation pairs retain authoritative meaning.

## Profile and face model

- [ ] `v/o/u/h` face frames are documented and shared by parse, geometry, measurement, render, and export.
- [ ] Face material-domain and local-thickness queries are implemented and tested.
- [ ] Certified B geometry is one coherent solid.
- [ ] Certified I geometry has correct independent web/flange dimensions and radii where available.
- [ ] Certified L geometry has correct legs/thickness/heel behavior.
- [ ] Certified U/M/T geometry has correct independent wall/flange/web semantics.
- [ ] RU/RO bar-versus-tube semantics are authoritatively resolved before certification.
- [ ] Unknown/lowercase/unsupported profile codes never return an empty or nominal certified success.
- [ ] No certified profile uses overlapping display prisms with internal faces.

## Feature geometry

- [ ] Every parsed operation has exactly one applied result or one source-linked blocking diagnostic.
- [ ] AK, IK, BO, and SC are applied to every certified profile/face cell.
- [ ] Through openings share exact/sewn entry, wall, and exit topology.
- [ ] Blind bottoms are explicit semantic faces at exact depth.
- [ ] Countersink/counterbore shoulders and core continuation come from one compound feature, not support-point heuristics.
- [ ] Slots preserve center, width, height/length, angle, depth, and end radii.
- [ ] SC/end cuts retain the semantically correct side and close the solid.
- [ ] Near-boundary features are clipped/applied correctly or block; no floating 360° wall surfaces.
- [ ] All unaffected material regions remain unchanged in section tests.

## Bevels and complex contours

- [ ] Mid-depth preparation has topology at the exact Y transition plane.
- [ ] Remaining land is dimensionally correct.
- [ ] Positive and negative Phi produce the documented directional difference.
- [ ] First pair, second pair, and both-pair cases pass.
- [ ] Y=0, Y=thickness, and double-sided cases pass.
- [ ] Adjacent unequal preparations have a defined valid transition or block explicitly.
- [ ] Concave, convex, narrow, and arc contours do not self-intersect/collapse silently.
- [ ] AK and IK preparations work on all certified faces/profiles.

## Canonical topology and precision

- [ ] Manufacturing semantics and canonical geometry use double precision.
- [ ] There is one immutable index/topology authority.
- [ ] All vertices/parameters are finite and indices valid.
- [ ] No degenerate or duplicate faces.
- [ ] Closed certified shells have exactly two incident faces per manifold edge.
- [ ] Winding is globally consistent and signed volume positive.
- [ ] Intended component, shell, and cavity counts match truth data.
- [ ] No coincident internal sheets or known self-intersections.
- [ ] Bounds, volume, sections, and feature dimensions meet approved manufacturing tolerances.
- [ ] Tolerances are classified, documented, recorded, and independent from display quality.

## Reported rendering regressions

- [ ] `3__D1__I_HEB400__L2000.nc1` top/bottom holes pass exact entry/depth/exit section checks.
- [ ] HEB web and opposite flange remain unchanged.
- [ ] `0008-SE0008...` and `DSTV_Beam...` face IK/BO operations are accounted for.
- [ ] `DSTV_Angle...` BO and all five bottom IK contours change the solid correctly.
- [ ] Frame_35 long crossing lines and HEB short fragments are explicit negative regressions.
- [ ] Every manufacturing-highlight curve has feature and topological ownership.
- [ ] Expected feature loops are complete/closed without duplicates.
- [ ] Zero arbitrary tessellation edges appear in the production manufacturing layer.
- [ ] Changing display tessellation alters smoothness/density only, not feature semantics/ownership.

## Camera and navigation

- [ ] Import and Fit/Reset frame both 63.5 mm and 9740.9 mm fixtures with configured margin.
- [ ] Fit passes wide, tall, square, and high-DPI viewport tests.
- [ ] Wheel uses full delta and multiplicative scale; equal notch totals give equal ratios.
- [ ] High-resolution/partial wheel events behave smoothly and reversibly.
- [ ] Min/max distance and near/far planes derive from scene bounds.
- [ ] Part remains unclipped across allowed zoom/orbit/pan states.
- [ ] One world-space pan implementation scales by distance/FOV/viewport.
- [ ] Top/bottom camera matrices are finite and pole-safe.
- [ ] All six cube faces pick correctly after arbitrary orbit and at 100/150/200% DPI.
- [ ] Drag ending over the cube cannot cause an accidental snap.
- [ ] View labels distinguish canonical from oblique/custom views.
- [ ] Camera-only commands never rebuild geometry.

## STL

- [ ] Certified export is blocked for fallback, preview, unsupported, stale, empty, or invalid geometry.
- [ ] ASCII output is invariant-culture and deterministic.
- [ ] Binary STL is available for production-scale output or an approved alternative is documented.
- [ ] UI/report states the millimetre assumption.
- [ ] Preflight checks indices, finite data, degeneracy, duplicates, winding, closure, components, volume, and operation coverage.
- [ ] Output writes to a temporary file, validates, and atomically replaces the destination.
- [ ] Cancellation/failure preserves the old destination and never reports success.
- [ ] Independent read-back preserves topology, bounds, volume, and key dimensions within tessellation tolerance.
- [ ] Locale matrix (`en-US`, `de-DE`, `fr-FR`) passes.
- [ ] Large export has progress, cancellation, and resource budgets.

## STEP

- [ ] Current polyline curve-set writer is disabled or unambiguously labeled experimental.
- [ ] Representation/schema ADR is approved.
- [ ] ISO 10303-21 header/data syntax passes a strict independent parser.
- [ ] Declared schema matches emitted entities.
- [ ] Product, product definition, shape relationship, root representation, context, placement, and units are present.
- [ ] Independent reader finds exactly the intended rooted solid(s), not loose wires.
- [ ] Millimetre units and overall dimensions are correct.
- [ ] Shell/topology validity passes after write and read-back.
- [ ] Promised analytic planes/cylinders/cones remain analytic.
- [ ] Bounds, volume, hole centers/diameters/depths, shoulders, angles, and lands round-trip within tolerance.
- [ ] NIST/other standards analysis produces no blocking findings where applicable.
- [ ] Agreed target commercial CAD matrix opens without repair prompt.
- [ ] Kernel/binding/native deployment and licensing obligations are documented and tested if applicable.

## UI and diagnostics

- [ ] Persistent `VALIDATED/APPROXIMATE/UNSUPPORTED/INVALID` status is visible.
- [ ] Blocking manufacturing diagnostics cannot be hidden as optional hints.
- [ ] Diagnostic rows navigate to source and geometry feature.
- [ ] Parts list/summary shows feature counts by face/type and unsupported/unaccounted count.
- [ ] Inline, toolbar, menu, palette, and shortcut commands share one eligibility/execution path.
- [ ] Global shortcuts respect text-entry/editing focus.
- [ ] Import reports per-file imported/duplicate/unsupported/failed outcomes.
- [ ] Previous valid document remains intact after failed import/build/export.
- [ ] Heavy parse/build/validate/export/list operations are background, cancellable, and stale-result safe.
- [ ] Settings are schema-versioned, validated, atomic, backed up, and recoverable.
- [ ] Parts List remains responsive on large/error-prone directories.

## Reliability, performance, and support

- [ ] Reference hardware, cold/warm methodology, and budgets are approved.
- [ ] HEB/angle reference cases meet interactive time, memory, and triangle/entity budgets.
- [ ] Complexity follows features/tolerance, not global part-length/small-hole subdivision ratios.
- [ ] Cancellation latency meets budget.
- [ ] UI/OpenGL/background/settings/export exception boundaries are tested.
- [ ] Diagnostic bundle is useful, bounded, consent-based, and redacts sensitive paths/data.
- [ ] Unsupported GPU/OpenGL behavior is actionable and non-destructive.

## Accessibility and platform

- [ ] All commands/diagnostics/canonical views are keyboard accessible.
- [ ] Focus order, accessible names, and visible focus pass review.
- [ ] Status is not conveyed by color alone; contrast passes in light/dark themes.
- [ ] UI passes minimum-size, large-font, 100/150/200% DPI, multi-monitor tests.
- [ ] Supported Windows, architecture, .NET, OpenGL, GPU, remote/VM, locale, and path matrix is published.
- [ ] Clean supported VMs install/start/open/render/inspect/export/close successfully.

## Open-source and release

- [ ] README documents purpose, prerequisites, build/run/publish, support matrix, units/tolerances, limitations, and representation boundary.
- [ ] CONTRIBUTING, SECURITY, code of conduct, changelog/release policy, and architecture/ADRs are present.
- [ ] Complete third-party notices/license inventory is reviewed.
- [ ] Fixture/reference provenance and redistribution permission are recorded; sensitive data is sanitized.
- [ ] Build outputs, logs, screenshots, local paths, and secrets are excluded from source/release packages.
- [ ] SDK and packages are pinned/locked; dependency vulnerability and license audits pass.
- [ ] CI actions are pinned according to the approved supply-chain policy.
- [ ] CI runs analyzers, full tests, export validation, benchmarks, and packaged-artifact smoke tests.
- [ ] Release is produced from a clean tagged commit with embedded version/commit.
- [ ] Executable/installer signing policy is satisfied.
- [ ] Checksums, SBOM, provenance/attestation, validation reports, and rollback instructions are published.

## Final release statement

- [ ] The machine-readable capability matrix exactly matches help/README/UI claims.
- [ ] Every certified matrix cell has current independent evidence.
- [ ] Preview-only cells are visibly labeled and cannot enter certified export.
- [ ] No unresolved P0 issue in this audit is waived without a written risk owner, rationale, scope, and expiry.
- [ ] Release label accurately describes maturity: development, alpha, beta, or production-certified scope.
