# Non-plate through-hole solid recovery validation

Validation date: 2026-08-05

Candidate branch: `agent/fix-profile-through-holes`

Starting source commit: `45734596bb97f9c5827ba75ce2c779bde289decd`

Candidate state: uncommitted geometry, regression-test, contract, and validation changes on top of
the starting commit. No release package was produced and no remote reference was changed during
this pass.

## Failure chain

The validated non-`B` path treated the detailed solid build as one all-or-nothing operation. On
the affected fixtures, a topology rejection during I-section component integration or a later
channel hole subtraction entered the broad fallback catch. That catch replaced the complete
feature mesh with coherent nominal stock, including holes that had unambiguous source geometry.

The overlay path is intentionally independent and rebuilt bounded `BO` entry/exit rings from
the nominal wall planes. The result therefore displayed correct rings with **Overlays** on while
the shaded mesh remained uncut when **Overlays** was off. The overlay was evidence of source
intent, not evidence of a physical subtraction.

## Implemented contract

`I`, `U`, and `M` profiles now have a topology-gated nominal-wall recovery after the primary
validated-solid path is rejected:

1. start from one coherent nominal profile mesh;
2. bind only finite, well-formed, non-countersunk `BO` rows with a positive diameter, a
   nonnegative through depth, and a complete footprint inside one unambiguous planar wall
   domain that does not overlap another recovered opening;
3. replace the paired wall-face regions with tessellated material faces containing the hole
   rings and add inward-facing barrel walls;
4. accept the recovered solid only if it remains one closed, consistently wound two-manifold
   component; and
5. mark only the source rows committed to that accepted solid as preview-applied.

The recovery does not relax Boolean/topology tolerances and does not use sampled triangle
deletion. Negative/non-finite depth, malformed slot data, overlapping/coaxial footprints, blind,
countersunk, out-of-domain, unsupported-face, or topology-invalid work remains blocked and
source-linked. A usable mixed result reports
`VALIDATED-SOLID-PREVIEW-PARTIAL`; an unavailable recovery still fails closed through
`VALIDATED-SOLID-PREVIEW-BLOCKED`.

The existing overlay builder remains separate. Channel fallback depth now follows the actual
nominal wall: Front/Behind rings use flange thickness and Bottom rings use web thickness. This
keeps the inspection rings aligned with the physical entry and exit planes without making the
overlay responsible for solid geometry.

Geometry cache identity advanced to
`validated-solid-preview-2026.08.05.1`, preventing reuse of older nominal-only processed meshes.

## Regression evidence

`NonPlateThroughHoleRegressionTests` contains redistributable generated U-channel and
rectangular-tube cases plus authorized local I/U fixture checks. The tests inspect `SolidMesh`
directly, independent of overlay rendering, and require:

- an empty center-axis ray through every recovered wall opening;
- retained material immediately outside the declared radius;
- a barrel intersection at the declared radius;
- meaningful volume removal from the nominal stock;
- one printable connected component;
- preview-applied accounting for physically committed `BO` rows;
- separate entry and exit overlay rings on the same physical wall planes; and
- no global blocked warning after a usable recovery.

Generated coverage includes Front and Behind channel walls plus Top and Bottom rectangular-tube
walls. A mixed I-section case combines one valid through hole with an overlapping through row,
a 5 mm blind row, and a negative-depth row. It proves that only the first changes the solid or
becomes preview-applied; all three unsafe/unsupported rows remain blocked with specific
`BO-SOLID-RECOVERY-OMITTED` evidence.

Authorized local fixture identity:

| Fixture | Bytes | SHA-256 |
| --- | ---: | --- |
| `0008-SE0004__DNA__U_MCP-200__L322p25.nc1` | 1,087 | `3803e2073f8ea96b812defda454d4e7e82c2dc3d0a82eb5a20b2ecfefb2fcbb6` |
| `0008-SE0008__DNA__I_S12X31-8__L943p7.nc1` | 2,194 | `ea47b515ceab4e5df6433b739c187cfc4d180411c956ba969e25dcb1a957c9e5` |

Fixture contents remain local and are not added or modified by this pass.

## Automated validation

SDK: .NET `8.0.422`

Focused physical-hole regression:

```powershell
dotnet test `
  .\tests\DSTVER.Tests\DSTVER.Tests.csproj `
  --configuration Release --no-restore `
  --filter "FullyQualifiedName~NonPlateThroughHoleRegressionTests"
```

Result: 6 passed, 0 failed. This includes generated U/M, mixed-operation I, and exact local I/U
cases.

Canonical bounded Release gate:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass `
  -File .\tools\validation\Invoke-BuildSmoke.ps1 `
  -Configuration Release
```

Evidence directory:

```text
artifacts/validation/20260805-223118-662-p24124-558acea7/
```

The machine-readable summary records:

- connected NuGet vulnerability audit enabled;
- locked restore passed;
- warnings-as-errors Release build passed;
- 685/685 tests passed;
- the source application remained alive for five seconds; and
- intentional process termination and descendant cleanup were verified.

`summary.json` SHA-256:
`24e957547ef630d0b27e0708977eea733cf4cccf568d927a5d72fac12d138272`.
Raw validation artifacts remain ignored by Git.

### Gate-repeat evidence

An immediately preceding exact-code gate reached 684/685 before the startup step because
`KeyedBackgroundWorkQueueTests.Dispose_CancelsActiveAndQueuedWork` observed its nominally queued
item finish before disposal. A 12-run focused stress check reproduced the failure once. The test
had enqueued that item before proving the first worker owned the single execution lane, so
semaphore scheduling could legally let the second delegate finish first.

The test now waits for the first worker's existing start signal before enqueuing the queued item;
production queue behavior is unchanged. The corrected lifecycle test passed 30/30 stress runs,
then the complete canonical gate above passed. Failed-run diagnostics remain under
`artifacts/validation/20260805-111823-698-p40788-78dc236a/` as retained negative evidence.

## Scope boundary and remaining visual check

Nominal-wall recovery is deliberately limited to verified planar walls on `I`, `U`, and `M`.
`L`, `T`, `RU`, and `RO` retain their existing fail-closed behavior after a rejected primary
build. The normal validated path may still apply supported features on those families, but this
pass does not claim equivalent recovery support.

There is no automated OpenGL framebuffer/golden-image harness. Before promotion, load the two
hashed local fixtures, wait for **PROCESSED**, disable **Overlays**, and orbit each part in all
four surface modes. Every listed hole must remain visibly open. Re-enable **Overlays** and verify
the yellow/blue entry/exit contours align with those same openings without changing geometry,
selection, camera, or processing state.
