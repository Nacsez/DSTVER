# Evidence register

## Path convention and audit limits

Code and fixture paths in this package are relative to the supplied `DSTVER/` directory unless prefixed with `../`. Line numbers refer to the audited snapshot and will move as implementation proceeds.

Audit limitations:

- no application code was changed;
- the audit environment did not contain the .NET SDK, so the current snapshot was not compiled/run;
- the repository was extensively dirty relative to HEAD `e356774`;
- the latest bundled successful build/test log predates later source changes;
- exact coordinate-reference and bevel-pair semantics must be locked from the normative diagrams/golden examples before code changes.

Confidence labels:

- **Confirmed** — direct source/fixture/log/artifact evidence.
- **Strong inference** — mechanism follows from multiple confirmed observations but was not rerun in this environment.
- **Decision required** — implementation/product choice, not an asserted fact.

## Repository/build evidence

| Evidence | Observation | Confidence |
|---|---|---|
| Git snapshot | HEAD reported as `e356774`; extensive staged/modified/untracked files | Confirmed |
| `../build-logs/20260221-231503/summary.json` | Successful historical Debug evidence with 23 tests on 2026-02-21 | Confirmed |
| March/April/June source and overlay artifacts | Critical builder/tests/logs postdate the successful log | Confirmed |
| `.github/workflows/ci.yml:1-28` | Windows restore/build/test only; no production export/release validation | Confirmed |
| `DSTVER.csproj` | `net8.0-windows`; OpenTK and LibTess dependencies | Confirmed |
| `Directory.Build.props:1-6` | Warnings are not globally treated as errors | Confirmed |
| repo root | no `global.json` or committed `packages.lock.json` found | Confirmed |

## Parser and standard evidence

| Evidence | Observation | Confidence |
|---|---|---|
| `Core/Parsing/DstvPartParser.cs:13-121` | Fixed header handling and block dispatch; unsupported codes warn | Confirmed |
| `DstvPartParser.cs:283-400` | AK/IK records reduced to numeric contour points/pairs; suffix/notch ownership absent | Confirmed |
| `DstvPartParser.cs:402-503` | BO uses token positions/numeric prefix and heuristic countersink classification | Confirmed |
| `Core/Domain/DstvModel.cs` | operation model does not retain full coordinate/fabrication/source semantics or compound feature identity | Confirmed |
| `Core/Parsing/TextParser.cs:239-307` | header conversion can become zero/default with debug-only visibility | Confirmed |
| `documentation/references/dstv_nc_eng.pdf`, pp. 10–11 | BO grammar, coordinate reference, through/blind, stepped and countersink companion-row examples | Confirmed by visual inspection |
| same PDF, pp. 13–14 | contour/notch information and signed preparation diagrams/pairs | Confirmed by visual inspection |
| `documentation/references/dstv_nc_eng_extract.txt:664-823,928-1036` | text counterpart for the above semantic areas | Confirmed |
| current fixture dialects | spacing/suffix placement differs across producers; compatibility needs explicit profiles | Confirmed; exact certification is decision/work required |

Important boundary: the audit confirms semantic loss and insufficient grammar. It does not prescribe an unverified final mapping for every reference qualifier or bevel pair. That must come from the authoritative standard examples and tests.

## Profile/path coverage evidence

| Evidence | Observation | Confidence |
|---|---|---|
| `Core/Geometry/DstvGeometryBuilder.cs:114-169` | all non-`B` profiles take `BuildLegacyProfileMesh`; only directional holes and overlays are handled | Confirmed |
| `DstvGeometryBuilder.cs:171-218` | richer B path applies contours/holes/cut planes before catch fallback | Confirmed |
| fixture inventory | 84 NC1 files: 47 B, 11 I, 9 L, 3 U, 14 M | Confirmed by audit enumeration |
| fixture IK inventory | 28 IK blocks across five files; 22 are on non-`B` profiles and are not applied to their solid | Confirmed by source branch + fixture enumeration |
| `DSTV_Angle...nc1:27-78` | face-specific AK/BO plus five bottom-face IK contours | Confirmed |
| `DSTV_Beam...nc1:49-70` | top/bottom BO plus front IK | Confirmed |
| `0008-SE0008...nc1` | multiple face-specific IK/operations on an I profile | Confirmed |

## Base mesh evidence

| Evidence | Observation | Confidence |
|---|---|---|
| `Core/Geometry/BuildMesh.cs:8-24` | positions plus two mutable index-like collections; no topology/ownership/normals/bounds contract | Confirmed |
| `Core/Geometry/MeshMath.cs:15-21,59-66` | Boolean subtraction and extrusion are not implemented | Confirmed |
| `MeshMath.cs:23-28` | plane cut explicitly leaves an open boundary | Confirmed |
| `DstvGeometryBuilder.cs:3662-3681` | legacy display triangles copied as independent mesh vertices | Confirmed |
| `Core/Rendering/ProfileRender.cs:96-191` | I constructed as separate top flange, bottom flange, web components | Confirmed |
| `ProfileRender.cs:194-275` | L constructed from overlapping leg prisms/connection faces | Confirmed |
| `ProfileRender.cs:59-90` | profile switch and simplistic legacy profile dispatch | Confirmed |
| `ProfileRender.cs:378-388` | plate fallback hardcodes 254 depth rather than requested length | Confirmed |
| `ProfileRender.cs:507-537` | RU tube annulus/end geometry duplicated | Confirmed |
| `ProfileRender.cs:583-597,774-783` | RO cap `AddQuad` pattern generates degenerate triangles | Confirmed |
| `documentation/DSTV_PROFILE_CODES.md:30-41` vs `ProfileRender.cs:75-80` | unresolved RU/RO bar/tube inversion | Confirmed conflict; normative resolution required |

## Directional holes and artifact evidence

| Evidence | Observation | Confidence |
|---|---|---|
| `DstvGeometryBuilder.cs:3684-3812` | subdivision/culling builds approximate directional openings | Confirmed |
| `DstvGeometryBuilder.cs:4082-4331` | repeated refinement and seven-sample/majority whole-triangle removal | Confirmed |
| `DstvGeometryBuilder.cs:3855-3983` | hole walls/rings and caps appended independently, using support/continuation heuristics | Confirmed |
| `DstvGeometryBuilder.cs:4773-4864` | output rewrites triangles without shared opening topology | Confirmed |
| `DstvGeometryBuilder.cs:4446-4738` | face mapping and thickness fallbacks; web/flange fallback may not reflect local material | Confirmed |
| `Core/Rendering/RenderMesh.cs:267-657` | reconstructs/suppresses feature edges from triangle adjacency and contour zones | Confirmed |
| `RenderMesh.cs:1504-1618` | fixed coordinate quantization and face-count/normal edge classification | Confirmed |
| `build-logs/overlay-debug/overlay-debug-20260618-215754-pid41912.log` | HEB build around 357k triangles, 2,388 contour polylines, ~64.6 s | Confirmed log evidence |
| `build-logs/overlay-debug/overlay-debug-20260618-220030-pid43016.log` | HEB/angle candidates and kept short/long segments near/intersecting hole zones | Confirmed log evidence |
| `testdata/stl-exports/DSTVER_Screenshot_20260618_180439.png` | visible yellow fragments around I-beam holes | Confirmed visual evidence |

Conclusion: face mapping in the inspected HEB case is grossly consistent with flange entry/exit planes. The strongest causal evidence points to sample-based cutting plus inferred triangle edges, not a proven simple top/bottom axis swap.

## Bevel and compound-hole evidence

| Evidence | Observation | Confidence |
|---|---|---|
| `DstvGeometryBuilder.cs:303-352` | B path separates through front/back operations from later directional partial-depth/countersink handling | Confirmed |
| `DstvGeometryBuilder.cs:3919-4055` | caps/continuation rely on support and descriptor heuristics rather than an explicit compound | Confirmed |
| `DstvGeometryBuilder.cs:4642-4669` | countersink radius inferred from angle/depth, not a grouped core stage | Confirmed |
| `DstvGeometryBuilder.cs:5187-5355` | preparation depth converted to inset, angle sign discarded via absolute value | Confirmed |
| `DstvGeometryBuilder.cs:5358-5417` | only top and bottom prepared rings are produced | Confirmed |
| `DstvGeometryBuilder.cs:5019-5145` | rings connected through full thickness; no transition-depth ring/land | Confirmed |
| `DstvGeometryBuilder.cs:5419-5507` | per-edge offset intersections can cross/fallback on complex contours | Confirmed |
| `TopPlate__DNA__B_FB448-21-0-12-7__L762.nc1` | bundled countersink/preparation regression material | Confirmed fixture |
| `1-EM1__D1__B_PL1-2X18__L457p2.nc1` | bundled signed preparation example | Confirmed fixture |

## Camera/UI evidence

| Evidence | Observation | Confidence |
|---|---|---|
| `UI/Forms/MainForm.State.cs:34-40` | fixed min/default/max camera distance 10/500/10000 | Confirmed |
| `MainForm.Rendering.cs:447-465` | wheel delta reduced to sign; cubic fixed-scale step and 35% cap | Confirmed |
| `MainForm.Rendering.cs:101-107` | fixed near/far 1/10000 | Confirmed |
| `MainForm.Rendering.cs:431-477` | reset/cube snap force distance 500; reset dirties geometry | Confirmed |
| `MainForm.Rendering.cs:110-171` | inconsistent right near-plane pan and middle clip-space `*1000` offset | Confirmed |
| `Core/Rendering/RenderCube.cs:134-189` | fixed hit rectangle, unrotated ray/cube picking | Confirmed |
| `RenderCube.cs:15-22` and `MainForm.Rendering.cs:532-540` | ±90° pitch with fixed UnitY up causes pole singularity | Confirmed mathematically |
| smallest/largest named fixtures | lengths 63.5 and 9740.9 mm | Confirmed |
| `MainForm.Import.cs:185-225` | separate raw read/parser reopen; status overwrite; weak validity state | Confirmed |
| `MainForm.Designer.cs:335-396`, `MainForm.Commands.cs:180-199,335-342,440-441` | inline export controls bypass centralized command eligibility | Confirmed |
| settings/Parts List/source inspector files cited in `07` | duplicated state, unused ImportPath, sync scans/layout issues | Confirmed source inspection |

## Export evidence

| Evidence | Observation | Confidence |
|---|---|---|
| `Core/Export/MeshIO/Step.cs:34-40` | missing `FILE_NAME` semicolon | Confirmed |
| `Step.cs:45-75` | only points, polylines, and `GEOMETRIC_CURVE_SET`; no shape/units/shell/solid | Confirmed |
| `testdata/stl-exports/test.step`, `thing.step` | saved files reproduce syntax/representation issue | Confirmed |
| `README.md:14-18`, `Resources/Help/exporting.html:74-97` | output described more strongly than actual curve set | Confirmed |
| `Core/Export/MeshIO.cs:14-51` | locale-dependent ASCII values; skips invalid data; allows empty/degenerate output | Confirmed |
| `MainForm.Import.cs:129-158` | export mesh cache/fallback path does not prove geometry current/exact | Confirmed |
| `tests/DSTVER.Tests/ExportTests.cs:10-31` | one B fixture and existence/length checks only | Confirmed |
| `plate with holes.stl` | 820 facets; coordinate-welded edge incidence two; positive volume in audit | Confirmed narrow artifact result |
| `smallplate.stl` | 412 facets; coordinate-welded edge incidence two; positive volume in audit | Confirmed narrow artifact result |

The saved STL results are positive but not release proof: no source/commit identity, no independent reader matrix, narrow profile coverage, and no dimensional/feature round-trip manifest.

## Test evidence

| Evidence | Observation | Confidence |
|---|---|---|
| `tests/DSTVER.Tests/GeometryTests.cs:838-1089,1413-1569` | angle/I edge tests use local points/endpoints and can miss crossing long segments | Confirmed |
| `GeometryTests.cs:1899-1922` | line buffers reduced to endpoint data for tests | Confirmed |
| `GeometryTests.cs:690-698` | triangle-count floor encodes brute-force refinement | Confirmed |
| geometry bevel tests | coarse maximum-delta checks rather than exact transition-depth/land sections | Confirmed source inspection |
| test directories | no geometry topology/manifold/operation-accounting, camera, or independent STEP validation suite | Confirmed |

## Open-source/release evidence

| Evidence | Observation | Confidence |
|---|---|---|
| `README.md` | very short; missing complete build/support/feature/safety material | Confirmed |
| project root | no CONTRIBUTING, SECURITY, code of conduct, or third-party notices found | Confirmed |
| fixture/log contents | original local paths and project/order-like identifiers occur in distributed material | Confirmed; redistribution rights require review |
| build/output directories | binaries, logs, screenshots, and build trees included in workbook | Confirmed |

## External primary references

These sources support format/toolchain implementation choices, not the interpretation of DSTV records:

- ISO, [ISO 10303-21:2016 overview](https://www.iso.org/standard/63141.html)
- Open Cascade, [STEP translator user guide](https://dev.opencascade.org/doc/overview/html/occt_user_guides__step.html)
- Open Cascade, [`STEPControl_Writer`](https://dev.opencascade.org/doc/refman/html/class_s_t_e_p_control___writer.html)
- Open Cascade, [`BRepCheck_Analyzer`](https://dev.opencascade.org/doc/refman/html/class_b_rep_check___analyzer.html)
- Open Cascade, [`ShapeFix_Shape`](https://dev.opencascade.org/doc/refman/html/class_shape_fix___shape.html)
- NIST, [STEP File Analyzer and Viewer](https://www.nist.gov/services-resources/software/step-file-analyzer-and-viewer)
- Microsoft, [NuGet lock-file guidance](https://learn.microsoft.com/en-us/nuget/consume-packages/package-references-in-project-files)
- Microsoft, [NuGet package auditing](https://learn.microsoft.com/en-us/nuget/concepts/auditing-packages)
- GitHub, [secure use of GitHub Actions](https://docs.github.com/en/actions/reference/security/secure-use)

## Evidence still required in the live development environment

- clean current Debug/Release build and test output;
- exact failure screenshots and geometry reports tied to fixture hashes;
- authoritative golden mapping for every coordinate qualifier and bevel pair;
- CAD-kernel architecture spike results and license/deployment review if pursued;
- fresh topology/volume/orientation analysis of generated outputs;
- independent STEP/STL read-back and target-CAD interoperability results;
- reference-hardware performance and memory baselines;
- clean Windows/GPU/DPI/accessibility/package smoke results;
- fixture provenance and redistribution approval.
