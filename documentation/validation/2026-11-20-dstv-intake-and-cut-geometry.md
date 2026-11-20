# DSTV intake and cut geometry review

## Scope

This pass follows the July 1998 seventh edition of the DSTV interface. It covers the file envelope and numeric grammar, slot and relief geometry, end cuts, and operations on additional planes. The acceptance target is a faithful visual mesh shared by the viewer and faceted exports. Bent shape reconstruction, bend deductions and camber remain deferred. The [block matrix](../DSTV_MATRIX_BLOCK_CODES.md) records the current behavior. [DSTV reference, pp. 5, 8–17 and 23](https://support.tekla.com/dist/sxf/document/dstv_nc_eng.pdf)

## Checks and results

| Case | Observable result |
| --- | --- |
| Header with and without comments, compact and separated letters, optional saw length | The nominal dimensions stay in their correct slots. Inspection and diagnostics retain the physical source line. The .nc extension is accepted by the import filter. |
| 24 mm tool and corner-center spacings of 100 and 60 mm | The unrotated outer envelope is 124 by 84 mm. The first radius center stays at the insertion point when rotated. |
| Marked relief corners | The actual perimeter follows the surrounding signed arcs. The marker row can select the associated boundary. |
| SC and skewed stock | Reversing a cut normal on a 100 by 40 by 10 mm plate retains either 8,000 or 32,000 cubic millimetres. A header-only 45 degree web cut retains 32,000. An SC end cut through the midpoint halves each of the ten standard stock families. |
| Numbered planes | Tests cover inclined drilling, a retained outer contour and an inner opening, redefinition of the same number, a malformed redefinition, constant-wall edge preparation, blind countersink depth and independent bores on one custom section. A rectangular tube retains its opposite wall. |
| Worked example on page 17 | Loaded the SO/PR section and its E1 definition. Both B1 bores are present together in one validated 950-triangle shell at 24 segments per curve. The reference input and local production samples are excluded from the repository. |
| Inspection and exchange | A bore in discarded stock has no remaining inspection target. Numbered-plane bore and contour rows select final physical edges. For the exchange regression, the STL and STEP reports match both the displayed triangle count and the same geometry fingerprint. |
| Local fixture corpus | All 85 files produce a closed, consistently oriented solid at 24 segments per curve. All 1,105 AK rows, 152 IK rows and 246 BO rows are accounted for in the displayed geometry. These counts include relief instruction rows. |

The local corpus contains two copies of one HEB400 file whose SI row ends before its text height. Both produce a source warning. Thirteen files use open two-point marking paths and four have markings clipped at the material boundary. The corpus establishes feature accounting and topology. Dimensional assertions on synthetic cases independently check which material was retained and how much.

## Limits relevant to release review

A numbered-plane through cut addresses the nearest material wall along the plane normal. A prepared contour on a wall with unresolved thickness shows its nominal footprint and carries a source diagnostic. Invalid or undefined planes and cuts that fail the closed-solid check retain a diagnostic. Cylindrical developed-contour bevels and ambiguous exits on RU solid bars retain their existing limitations in the [profile matrix](../DSTV_PROFILE_CODES.md).

## Repeating the checks

Run the Release build and redistributable suite with the desktop smoke harness. In a checkout containing the authorized local fixtures, run the local trait separately. The development evidence directory also contains the per-file corpus results, reference-example result, TRX files, and OpenGL driver and first-frame logs.

```powershell
.\tools\validation\Invoke-BuildSmoke.ps1 -Configuration Release -TestFilter "FixtureSource!=Local" -VerifyOpenGl
dotnet test tests/DSTVER.Tests -c Release --no-build --filter "FixtureSource=Local"
```
