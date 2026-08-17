# Solid/overlay parity and popup-hover validation

- Date: 2026-08-17
- Status: automated Release validation complete; target-GPU/manual confirmation pending
- Scope: normal physical contour provenance, L-profile through-hole recovery, I-section internal
  feature edges, and shared popup/default-button hover contrast

## Accepted behavior

The normal contour overlay is a presentation of geometry in the displayed solid. It is not a
second source-intent preview:

1. a `BO` entry/exit ring is eligible only when its opening survived into `SolidMesh`;
2. a successfully integrated `AK` or `IK` boundary must be discoverable in the prepared physical
   feature-edge buffer;
3. rejected, unsupported, outside-domain, no-effect, or topology-invalid `BO`/`AK`/`IK`/`SC`
   rows remain source-linked in operation disclosure, diagnostics, and logs without appearing as
   viewport rings or paths; and
4. exports continue to exclude line overlays while carrying the same physical mesh and operation
   disclosure gates.

Geometry results retain a stable pre-feature `ProfileBoundarySourceMesh` for validation and
dimensional comparisons. Rendering uses the topology-faithful `FeatureEdgeSourceMesh` when it is
available. This lets an integrated I-section internal cut contribute its final-topology boundary
without turning triangulation or rejected source paths into physical contours.

Nominal-wall through-hole recovery now includes `L` profiles. It accepts only unambiguous through
holes on the Front/vertical leg and Bottom/horizontal leg inside their paired material domains,
and only after the recovered body remains one closed, consistently wound two-manifold component.

Popup and modal buttons share the application lifecycle palette. In particular, a neutral
**Cancel** action must retain readable foreground/background contrast during Light-theme hover;
the correction is global rather than tied to one dialog.

## Automated regression

Run the focused Release slice first:

```powershell
dotnet test .\tests\DSTVER.Tests\DSTVER.Tests.csproj -c Release --filter "FullyQualifiedName~GeometryOverlayParityRegressionTests|FullyQualifiedName~NonPlateThroughHoleRegressionTests|FullyQualifiedName~FallbackOverlayRegressionTests|FullyQualifiedName~ValidatedSolidPreviewTests|FullyQualifiedName~ThemedDialogLayoutTests|FullyQualifiedName~ButtonVisualContractTests"
```

The slice must establish all of the following:

- the local I-section fixture's applied internal contour exists in prepared feature edges while
  the stock snapshot remains pre-feature;
- Frame 34 and the angle regression fixture contain physical Front-leg openings for every
  published pair of BO rings;
- generated eligible Bottom-leg angle holes remain physical, bounded, topology-valid, and paired
  with exactly two rings;
- unapplied BO rings and AK/IK/SC fallback paths are absent from the normal contour buffer;
- operation accounting credits only holes/features committed to the displayed solid; and
- final-caption and shared button lifecycle palettes preserve hover contrast, including a
  Light-theme neutral/Cancel action.

Then run the repository Release gate:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\validation\Invoke-BuildSmoke.ps1 -Configuration Release
```

### Focused result

The exact focused command above passed **48/48** tests in Release in 14 seconds. It covered the
angle Front/Bottom through-hole recovery, I-section internal-edge parity, physical-only fallback
overlay policy, popup sizing, and shared Light/Dark button-state contrast.

The isolated Parts List lifecycle, alias, and test-settings-scope follow-up passed **25/25** tests
in Release in 2 seconds.

### Full Release gate

The validated working tree was based on `main` commit
`8b915db97a3a6bb4d1fa9d2ac3e80aaf86342534` with the documented rendering/UI changes still
uncommitted. `git diff --check` passed.

`artifacts/validation/20260817-083549-740-p34520-00302160/summary.json` records the clean final
gate. Its SHA-256 is
`92dd42e5594d66821d8c9c60fe12a3d3e1365ecdb432309f3e4fef0a0fbf2712`:

- pinned user-local .NET SDK 8.0.422 resolution: passed;
- locked restore and NuGet audit: passed;
- Release build: passed with zero warnings and zero errors;
- complete suite, including local NC1 fixtures: **1,115/1,115 passed**;
- executable launch: remained healthy for the five-second smoke interval and was terminated
  intentionally by the harness; and
- total gate duration: 172.42 seconds.

An earlier retained gate,
`artifacts/validation/20260817-081111-467-p37464-1eb84e74`, exposed test contamination rather
than an application failure: Parts List STA tests wrote the real `%LOCALAPPDATA%` dialog-settings
file, whose atomic temporary-file creation was blocked by the managed workspace sandbox. This
caused five lifecycle timeouts and ten downstream alias failures. The tests now use a nested,
execution-scoped `AsyncLocal` INI directory with unique temporary roots. Production settings
paths and atomic-write behavior are unchanged. The failed-first artifact is retained as root-cause
evidence.

## Manual target checks

1. In Light theme, open Settings and each confirmation/details popup that exposes **Cancel**.
   Hover, press, move away, disable/re-enable where available, and repeat with a custom accent.
   The caption must remain readable in every lifecycle state. Repeat a representative route in
   Dark theme and at 8 pt/18 pt plus 100/150/200% DPI.
2. Process `Frame_34__DNA__L_L50-50-7-8__L4301p89.nc1` and
   `DSTV_Angle__DNA__L_L38-1-38-1-3-18__L304p8.nc1`. With Overlays off, every eligible Front-leg
   BO location must be visibly open through the solid. With Overlays on, each physical opening
   must have two aligned rings and no ring may sit on uncut material.
3. Use a generated or available angle containing an eligible Bottom-leg BO and repeat the same
   through-solid/two-ring check.
4. Process `DSTV_Beam__DNA__I_UC152-4-152-4-6-35__L304p8.nc1`. Verify the integrated internal
   opening remains visible with Overlays off and gains its complete aligned rectangular boundary
   with Overlays on.
5. Process `DSTV_Channel__DNA__U_PFC76-2-38-1-6-35__L304p8.nc1`. Blocked/unapplied source work
   must remain available in disclosure and diagnostics without creating a false physical ring,
   diagonal, bowtie, or duplicated perimeter.
6. Orbit and zoom each profile in all four surface modes and both themes. The parity result must
   survive presentation changes, and the prior visible/hidden contour classification, shading,
   marking, countersink, camera smoothing, and responsive status/button behavior must remain
   unchanged.

Manual results remain pending maintainer testing; screenshots and any source-linked diagnostics
should be attached to this record only after they are actually observed.
