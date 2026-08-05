# Local contour, marking, and Help regression recovery

Validation date: 2026-08-05

Starting source commit: `69a3154e4431a305eeaff2d5346fd974e8a4aa4c`

Source branch: `integration/beta2-icons`

Remote policy for this pass: **isolated**. No fetch, pull, merge, rebase, cherry-pick, push, or
remote API operation was performed. The locally stored `origin/main` reference remained at
`c6e81ed`; it is not evidence of the server's current state. The developer-reported outside
commit is intentionally deferred until the local regression pass is accepted.

## Why earlier fixes disappeared

The local history audit confirmed two different regression paths.

1. Safety checkpoint `27752b07820c349bc14ab0c11e4703f2d0a8a9ab` is not an ancestor of the
   current integration branch. Its parent and the current integration line share merge base
   `99538e236e1f8411efc87a4376e9ef62cc9c08df`, while the later beta integration descended
   through `c6e81ed`. The checkpoint's fallback-contour safeguard, exact affected fixtures,
   and tree/article Help shell were therefore omitted.
2. Earlier ancestor `9c1e23d` contained face-dependent legacy text compensation. Later
   geometry integration commit `fb401a0` removed that compensation and left the face sign
   unused by the marking-axis calculation, allowing text frames on opposite material faces to
   become mirrored.

This pass did not merge either historical commit wholesale. It recovered the demonstrated
intent selectively on top of the current beta.4 processing, UI, settings, and export behavior.

## Recovered contracts

### Validated-solid fallback overlays

When validated Boolean construction is rejected, the displayed object is coherent nominal
stock. Unapplied AK, IK, and SC source paths are no longer inserted into the same physical-edge
buffer as that stock. Doing so had produced the pictured false I/U diagonals, channel bowties,
duplicated angle perimeters, and incorrect visible/hidden classification.

The source operations remain available in source data and diagnostics. Bounded BO entry/exit
rings remain eligible because they are coherent face-plane evidence. Geometry algorithm
identity `validated-solid-preview-2026.08.04.1` invalidates cached presentations produced by the
older policy.

Exact local fixtures locked by the regression suite:

- `0008-SE0008__DNA__I_S12X31-8__L943p7.nc1`
- `0008-SE0004__DNA__U_MCP-200__L322p25.nc1`
- `Frame_34__DNA__L_L50-50-7-8__L4301p89.nc1`
- `DSTV_Channel__DNA__U_PFC76-2-38-1-6-35__L304p8.nc1`

### SI/Sn text readability

For both B and legacy profile coordinates, the renderer compares
`cross(textAdvance, textUp)` with the outward material-face or aligned reference-plane normal.
If the frame faces inward, only the glyph's advance coordinate is reflected inside its exact
pre-existing minimum/maximum extent. This makes asymmetric text readable without changing its
surface plane, angle, vertical direction, or world-space bounding footprint.

Coverage includes Front, Behind, Top, and Bottom for both coordinate families; a non-zero
27-degree marking angle; asymmetric multi-character text; and forward/reversed S1
reference-plane definitions. A thin-stock corner case proves that a closer perpendicular side
wall cannot override the intended reference-plane normal or move the 0.2 mm display lift into
the material.

### Offline Help

All installed Help articles again use a fixed, grouped knowledge-base tree with flat article
sections rather than capsule/card/panel dashboards. A compact ES5 search index covers all nine
articles without a network or external service. Runtime theme injection preserves readable
link, focus, capability, code, table, and navigation colors.

The restored shell retains the newer documentation for:

- `NOT PROCESSED`, `PROCESSING`, `PROCESSED`, and `PROCESSING ERROR`;
- selection-independent pre-rendering and completed/total footer progress;
- Parts List drag-range selection;
- System, Light, and Dark themes plus all viewport backgrounds, including blue;
- None, Small, and Large command icons; and
- current topology-gated beta export behavior.

## Automated evidence

The canonical repository runner was used for every gate with the user-local pinned .NET
8.0.422 SDK, locked restore, warnings-as-errors Release build, bounded tests, TRX evidence, and
a verified five-second application startup smoke.

Focused regression run:

```text
artifacts/validation/20260805-001634-775-p13064-53dbfd31/
35 passed, 0 failed; total runner duration 9.43 seconds
```

Complete redistributable slice:

```text
artifacts/validation/20260805-001652-379-p42016-071175ec/
500 passed, 0 failed; test duration 3.08 seconds; total runner duration 9.83 seconds
```

Complete local-fixture slice:

```text
artifacts/validation/20260805-001713-219-p41816-7fa8b095/
79 passed, 0 failed; test duration 156.31 seconds; total runner duration 163.08 seconds
```

NuGet vulnerability auditing was skipped for these network-restricted local runs. Package
resolution remained locked and all compile/test/startup gates ran, but the latest connected
dependency-audit evidence remains the 2026-07-25 run recorded in
`documentation/BUILD_VALIDATION.md`.

## Remaining visual check

There is no automated OpenGL framebuffer/golden-image harness. The model-space and prepared
render-buffer tests prove that unapplied source paths cannot enter the physical contour buffer
and that corrected glyph strokes retain their exact placement. Before the next release package,
briefly orbit the four listed open-profile fixtures and inspect asymmetric marking text from the
outward side of each affected face. The server-side outside commit must remain separate until
this local candidate is accepted; only then should its patch be surveyed and selected changes
integrated deliberately.
