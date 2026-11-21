# Channel arcs, angle miters and source selection

Two production NC1 files exposed errors that closure checks alone had missed. The comparison uses development build `10ffa39` as the baseline and 24 segments per circle as the default viewing detail.

| Reproduction | Cause | Acceptance check |
| --- | --- | --- |
| On the 304.8 mm PFC channel, six upper slots looked pinched while the six lower slots looked rounded. | AK/IK expansion interpreted the signed radius in the same coordinate orientation on every face. The DSTV outside view reflects the X/transverse axes on the top and behind faces. | All twelve slots span 25.40 mm along the part and 12.70 mm across the flange. Selecting either end of each slot reaches its 6.35 mm semicircular extremum on the correct flange. Synthetic tests also cover both vertical faces. |
| The 45-degree start miter on the 38.1 mm angle had a step where the web met the 3.18 mm inner radius. | The planar stock builder extended the web contour into the rounded heel at a constant longitudinal position. The rounded NC1 coordinate also differed from the analytic cut plane by 0.01 mm. | Both wall skins must agree with the header miter to continue it into the root. The reported part's start-cap vertices lie on the 45-degree plane within 0.001 mm. The end face has one continuous rim. |
| Close-up outlines and the selected miter stopped short around the heel. | Viewport edge filtering discarded short pieces of sharp edges. Inspection projected the AK only onto its nominal flat wall. | Every edge on the angle's start-cap boundary is present in the viewport line buffer. Every segment of its rounded heel is also present in the target for physical line 35. The visible selection follows the radius. The viewer draws the occluded edge with its usual dashed style. |

The arc transformation follows the coordinate diagram and contour sign convention in the DSTV seventh edition, pages 8 and 13. NC1 radii retain their original signs in the reader. The geometry-builder version advances so that reopening a part rebuilds cached geometry. [DSTV interface specification](https://support.tekla.com/dist/sxf/document/dstv_nc_eng.pdf)

## Reproduction and evidence

- Open `DSTV_Channel__DNA__U_PFC76-2-38-1-6-35__L304p8.nc1`. Inspect the open side and select line 72 to follow the first upper slot's curved end.
- Open `DSTV_Angle__DNA__L_L38-1-38-1-3-18__L304p8.nc1`. Look into the open angle from the start of the part. Zoom into the junction, then select line 35.
- Run `dotnet test tests/DSTVER.Tests -c Release --filter FullyQualifiedName~ProfileContourInspectionTests`. The four-face and synthetic miter regressions run in public CI. The production-file tests use the local fixture collection.
- Five of the sixteen focused cases fail when run against the previous application binary. All sixteen pass on the updated build. The local corpus produces 85 closed solids at default detail with the same per-file operation accounting and warning-code sets as before. Both reported parts also produce closed solids with all their AK, IK and BO operations accounted for at 8, 48 and 96 segments per circle.
- The workspace evidence is in `research/2026-11-20-dstver-ui-ux/refinement-build`. The screenshots come from the Windows viewer's OpenGL framebuffer at matching camera positions. The directory also holds the portable build, TRX results, per-file topology reports and viewer logs.
