# Public-beta renderer/export/UI hardening validation — refreshed 2026-07-25

## Connected Release validation

Final command:

```powershell
$env:DSTVER_DOTNET_PATH = 'C:\tmp\dotnet-sdk-8.0.422\dotnet.exe'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File `
  .\tools\validation\Invoke-BuildSmoke.ps1 `
  -Configuration Release `
  -StepTimeoutSeconds 600 -TestTimeoutSeconds 1200 `
  -TotalTimeoutSeconds 1800
```

Result: passed. Local evidence is in the ignored directory
`artifacts/validation/20260725-112726-075-p12192-d67cfe79/`.

- SDK resolution evidence: passed and identified the explicit pinned SDK host;
- locked restore: passed;
- connected NuGet vulnerability audit: enabled and passed without NU1900 or a
  vulnerability warning;
- Release build with warnings as errors: passed with 0 warnings and 0 errors;
- tests: 403 passed, 0 failed, 0 skipped; the TRX evidence gate independently
  confirmed that 403 tests actually ran;
- application startup: remained alive for the 5.06-second smoke window and was
  terminated intentionally with process exit verified;
- total bounded-run duration: 173.49 seconds.

The summary explicitly records `nuGetAuditEnabled: true`; the earlier offline
fallback is no longer the final publication evidence.

## Final independent-audit closure

After the earlier 379-test gate, an independent diff audit found four disclosure/accounting
gaps. The final tree now:

- embeds a compact display-role/unit marker in the validated-STL solid name (amended on
  2026-07-25 to `DSTVER_DISPLAY_MODEL_APPROX_UNITS_MM_<geometry-hash-prefix>`);
- reconciles canonically applied, preview-applied/partial, and unapplied/unresolved source rows;
- records successful B-profile AK/IK/BO/SC preview application individually while leaving
  unsupported, invalid, no-effect, and fallback operations blocked; and
- proves with source-accounting records that a failed validated-solid attempt promotes no
  operation to preview-applied.

A post-fix audit then found that a distant unreferenced vertex could inflate the scale-derived
weld tolerance despite being absent from serialized triangles. Bounds, welding, and volume
tolerances now derive only from vertices referenced by complete index-valid triangles; a
dedicated outlier regression proves the unused coordinate cannot change the closed-manifold
result or weld policy.

Historical progression: three B-profile accounting regressions plus the unused-outlier
regression first raised the complete suite from 379 to 383 tests. Responsive-presentation,
viewport-visual, marking-layer, countersink-topology, and export-language contracts then
raised it to 399. The final real-TopPlate export, rejected-stage overlay, render-buffer
preparation, and related release contracts are included in the current 403-test gate above.

Post-amendment consumer fixtures were regenerated under
`artifacts/validation/20260725-export-consumers-r5/` and
`artifacts/validation/20260725-heb400-consumers-r9/`, with compound-countersink evidence under
`artifacts/validation/20260725-topplate-countersink-consumers-r1/`. Their current manifests
bind canonical geometry hashes to fresh container hashes and to the display-role language:
`DSTVER_DISPLAY_MODEL_APPROX_UNITS_MM_<geometry-hash-prefix>` for STL and `REASONABLE
APPROXIMATION FOR DISPLAY AND VISUALIZATION` for STEP. The linked consumer records contain
the current hashes and independent FreeCAD/CuraEngine results, so these files directly
represent the current labeling and geometry.

## Historical gate iteration evidence

An earlier connected run under
`artifacts/validation/20260723-212819-148-p23992-f3f403fe/` correctly failed:
378 of 379 tests passed, while one help-content contract still expected the old
phrase “shaded polygonal B-rep” after the claim was deliberately narrowed to
“shading-capable.” The assertion was updated, its focused 2-test class passed,
and the complete gate at that stage then passed. The current 403-test gate supersedes
those historical totals.

The runner's failure-evidence self-test also passed. It verifies that a missing
SDK and a native process-start exception both leave a failed step log and
`summary.json` rather than exiting without artifacts. The final self-test summary is retained
at
`%TEMP%\DSTVER-validation-runner-selftest\20260725-113100-657-p26852-12ef0e10\self-test-summary.json`:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File `
  .\tools\validation\Test-BuildSmokeFailureEvidence.ps1
```

## Independent geometry consumers

- [Synthetic box STL/STEP validation](2026-07-23-beta-export-consumer-validation.md)
- [Feature-applied HEB400 STL/STEP validation](2026-07-23-heb400-consumer-validation.md)
- [Real-fixture TopPlate countersink STL/STEP validation](2026-07-25-topplate-countersink-consumer-validation.md)

The HEB400 evidence covers one topology-gated 15,606-triangle, 7,783-vertex
component with eleven dimensionally ray-checked BO holes and three face-specific
planar AK footprints. FreeCAD reported both the faceted STEP and STL as closed
solids, and its STL point count exactly matched the canonical writer snapshot.
CuraEngine completed STL ingestion, polygon construction, layer-part construction,
inset/skin, and support preparation without a mesh-repair diagnostic; the remaining
Cura GUI/profile check is manual. The fixture's declared 27 mm root radius and
AK depth preparations remain explicit beta approximations rather than exact claims.
Operation disclosure reconciles zero canonically applied rows, 35 preview-applied/partial
rows, and one unapplied/unresolved row; all eleven BO rows are represented and none is
mislabeled as omitted.

The TopPlate evidence covers one topology-gated 732-triangle, 362-vertex component with a
Front-face Ø114.3 mm entry, 6.35 mm-deep 90° taper, and Ø101.6 mm through core. FreeCAD
reported the STEP and STL as closed solids with the expected 762 × 448.21 × 12.7 mm bounds.
Its independent STEP probe measured radii 57.15, 50.8, and 50.8 mm at the entry, shoulder,
and exit planes. CuraEngine completed ingestion and layer preparation without a repair or
non-manifold diagnostic; its bare generic profile again stopped before printer-specific
G-code export.

The internal exchange gate establishes closed-manifold, orientation, connectivity,
and positive-volume invariants. It does not test every possible triangle
self-intersection or guarantee a viable slicer toolpath; the FreeCAD/CuraEngine
checks are representative independent-consumer evidence, and the actual Cura GUI
profile remains the release sign-off boundary.

## Remaining manual gates

- use the
  [`public-beta manual release checklist`](2026-07-23-beta-release-manual-checklist.md)
  to record the candidate commit, results, and evidence;
- the display-scale/font/density/window-size matrix in
  [`documentation/BUILD_VALIDATION.md`](../BUILD_VALIDATION.md);
- shaded and overlay-off inspection of the HEB400 AK/BO features;
- shaded and layer-preview inspection of the TopPlate compound countersink;
- Cura GUI slicing with a resolved printer/material/quality profile.

## Remaining implementation/evidence gaps

- exact I-section root-radius and depth-lofted AK/IK preparation construction;
- representative channel, tube, blind/counterbore, and SC feature
  evidence before claiming those paths as physically complete.
