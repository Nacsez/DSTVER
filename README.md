# DSTVER

DSTVER is a Windows DSTV/NC1 source inspector, parser, and 3D visualizer undergoing a
gated canonical-geometry migration.

The current audit branch is intentionally fail-closed for manufacturing claims. No
profile/feature/export capability is yet advertised as release certified. The application
displays `VALIDATED`, `APPROXIMATE`, `UNSUPPORTED`, or `INVALID` document state. A usable
processed display mesh may be written only through explicitly acknowledged reference
exports; certified export remains blocked unless exact source, semantic, topology,
operation-accounting, and consumer evidence agree.

## Current safety posture

- One immutable `SourceSnapshot` captures exact bytes, text, encoding/newlines, line
  index, file metadata, canonical path, and SHA-256. Inspector and parser consume that
  same snapshot.
- Lossless lexemes retain raw fields, suffixes, signs, fabrication codes, and source
  spans. Unsupported standard semantics produce source-linked blocking diagnostics.
- Every manufacturing data row has exactly one operation-accounting record.
- Canonical topology is immutable, double precision, source-owned, and validated with a
  recorded 0.05 mm dimensional tolerance distinct from display chord tolerance.
- UI export routes are centralized. Usable processed meshes may write deterministic
  `Preview STL` or `Experimental Wire STEP` reference files after explicit acknowledgement.
  Both are permanently labeled `APPROXIMATE PREVIEW - NOT FOR MANUFACTURING`; display
  overlays and unapplied operations are excluded, and STL assumes millimetres.
- Certified STL and production STEP remain blocked. Experimental Wire STEP is a
  product-rooted triangle-wire geometric curve set, not a face, shell, B-rep solid, or
  interoperable manufacturing model.
- Deterministic ASCII/binary STL serialization, internal read-back, cancellation,
  progress, atomic replacement, and output hashing are implemented as a candidate
  pipeline. Its release-certification flag remains false pending a separately pinned
  reader and independent per-feature dimensional validation.

`PROCESSED · APPROXIMATE` means processing completed successfully enough to produce a
usable review model, while certified source semantics or canonical topology remain
incomplete. Reloading and reprocessing unchanged source deterministically rebuilds the
same evidence; it is not a certification upgrade.

The live gate ledger is
[`documentation/audits/2026-07-09/IMPLEMENTATION_STATUS.md`](documentation/audits/2026-07-09/IMPLEMENTATION_STATUS.md).

## Build and test

Requirements:

- Windows x64;
- the .NET 8 SDK version pinned by `global.json`;
- PowerShell for the bounded validation runner.

```powershell
dotnet restore DSTVER.sln --locked-mode
dotnet build DSTVER.sln -c Release --no-restore -warnaserror
dotnet test tests/DSTVER.Tests/DSTVER.Tests.csproj -c Release --no-build --filter "FixtureSource!=Local"
```

The canonical repository-local validation command adds bounded timeouts, process-tree
cleanup, locked restore, warning-as-error build, test artifacts, and a startup smoke:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\validation\Invoke-BuildSmoke.ps1 -Configuration Release
```

See [`documentation/BUILD_VALIDATION.md`](documentation/BUILD_VALIDATION.md) for evidence
locations, filters, timeout policy, and diagnostic logging controls.

## Repository layout

- `App/`: application entry point and startup wiring.
- `Core/Domain/`: source snapshot, diagnostics, lifecycle, and operation accounting.
- `Core/Parsing/` and `Core/Semantics/`: lossless source model and typed manufacturing semantics.
- `Core/Geometry/Topology/`: canonical topology, tolerances, and fail-closed validation.
- `Core/Rendering/Camera/`: pure bounds-aware camera and interaction math.
- `Core/Export/`: export contracts/preflight and candidate STL pipeline.
- `UI/`: WinForms presentation and centralized command routing.
- `Infrastructure/`: settings, theming, and application services.
- `tests/DSTVER.Tests/`: redistributable synthetic tests plus local-fixture characterization.
- `documentation/`: architecture, QA handoff, standards mapping, decisions, and evidence.

## Fixture and provenance policy

Project/customer-like NC1 files, generated exports, screenshots, raw logs, and local
standard mirrors are retained locally and excluded from redistributed CI until provenance
and redistribution rights are approved. Tests marked `FixtureSource=Local` exercise that
evidence only on authorized development machines. Synthetic tests and safe minimal cases
remain redistributable.

## Architecture decisions

- [`ADR-0001: Canonical Solid Engine`](documentation/architecture/ADR-0001-canonical-solid-engine.md)
- [`QA implementation decisions`](documentation/audits/2026-07-09/IMPLEMENTATION_DECISIONS.md)
- [`Audit evidence index`](documentation/audits/2026-07-09/EVIDENCE_INDEX.md)

No push, pull request, release tag, or publication is part of the local audit integration
work without separate authorization.

## Project governance

- [`CONTRIBUTING.md`](CONTRIBUTING.md)
- [`SECURITY.md`](SECURITY.md)
- [`CODE_OF_CONDUCT.md`](CODE_OF_CONDUCT.md)
- [`CHANGELOG.md`](CHANGELOG.md)
- [`RELEASE_POLICY.md`](RELEASE_POLICY.md)
- [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md)

## Run the interactive application

The application launcher is independent of smoke tests and unit tests. From the workbook
folder, double-click `Launch-DSTVER.cmd`, or run:

```powershell
.\Launch-DSTVER.cmd
```

When the workbook folder is open in VS Code, select **DSTVER: Run application** in the
Run and Debug view and press F5. Both routes target only `DSTVER.csproj`; they do not invoke
the solution test project or the bounded smoke runner. The launcher reuses restored packages
for normal starts and performs a locked restore only when the project or package lock changes.
