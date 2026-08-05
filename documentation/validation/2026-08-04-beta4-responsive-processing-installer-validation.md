# DSTVER 0.1.0-beta.4 responsive-processing and installer validation

Validation date: 2026-08-04

Source commit: `e547e7cbd00d7053a17aee864a9037bb687bc823`

Source branch: `integration/beta2-icons`

Worktree at build time: clean

## Scope

This candidate regression-protects the following behavior:

- alerts, status/progress surfaces, Parts List, Settings, Command Search, DSTV line numbers,
  export descriptions, and viewport HUD content measure their text and wrap or scroll instead
  of clipping at the supported 8-18 point font sizes;
- Compact and Comfortable density can be changed after a large-font pass without retaining
  stale minimum heights, and the ribbon centers the complete icon/caption block vertically;
- saved pane widths carry their source DPI, legacy widths use a documented 96-DPI baseline,
  and restored window geometry is clamped wholly into the selected monitor working area;
- multi-part detailed processing is keyed by loaded part and source/options identity, continues
  independently of selection, retains successful results, and never drives tree selection;
- selecting a queued part can publish its independent nominal preview, while selecting a
  completed part binds the retained result without a false `PROCESSING` transition;
- overlapping batches use one deduplicated completed/total footer ledger, and Remove, Clear
  All, Reprocess, settings-identity changes, and shutdown reject stale work publication; and
- project rows use only `NOT PROCESSED`, `PROCESSING`, `PROCESSED`, and `PROCESSING ERROR`.

The design and cleanup contracts are recorded in
`documentation/architecture/ADR-0004-selection-independent-part-processing.md`.

## Release command

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File `
  .\tools\release\Build-Release.ps1 -Version 0.1.0-beta.4 -SkipNuGetAudit
```

The normal connected run was attempted first. NuGet's advisory service at
`https://api.nuget.org/v3/index.json` was unreachable and produced `NU1900`; the documented
offline fallback was therefore used. It still performed a locked restore, warnings-as-errors
build, tests, both startup checks, payload verification, and installer smoke test. The last
connected vulnerability audit remains the successful 2026-07-25 run recorded in
`documentation/BUILD_VALIDATION.md`; a connected audit remains required before publication.

The build used .NET SDK 8.0.422 and Inno Setup 6. The ignored local evidence directory is:

```text
artifacts/release/DSTVER-0.1.0-beta.4-win-x64-20260804-232649-328/
```

## Automated result

Status: **passed**.

- Locked offline restore passed.
- Warnings-as-errors Release build passed with zero warnings and zero errors.
- All 479 redistributable tests passed; zero failed and zero were skipped.
- The additional local-fixture slice passed 75/75 in 2 minutes 42 seconds.
- The 21 queue/cache/request-generation concurrency regressions passed in ten consecutive
  runs (210/210 executions).
- Source-built and self-contained published applications each remained alive for their
  required five-second startup windows and were terminated intentionally.
- Payload validation passed for 532 files and 178,691,512 bytes, including required native
  and .NET runtime files, reviewed command PNG hashes, project and third-party legal files,
  and nested SHA-256 manifests.
- Executable product version
  `0.1.0-beta.4+e547e7cbd00d7053a17aee864a9037bb687bc823` passed the requested-version gate.
- Inno Setup installed the package into a disposable current-user path, the installed
  application started, and silent uninstall removed the application, registry key, and Start
  Menu entry.
- Independent post-build SHA-256 recalculation matched the generated checksum manifest.
- Authenticode status is `NotSigned`, as intentionally expected for this beta stage.

Installer:

```text
DSTVER-0.1.0-beta.4-win-x64-setup.exe
52,253,240 bytes
SHA-256 30479151b81d800a7000300e3c1603a4fe12ac24a4bb013a098513d2e448aa3d
```

Portable comparison package:

```text
DSTVER-0.1.0-beta.4-win-x64-portable.zip
73,241,442 bytes
SHA-256 31a11bcdb757d037df756be2a7f26b43dd707450b8492eee3cd7a553bda9a1b4
```

## Remaining external validation

The automated gate proves repeatable compilation, tests, payload integrity, startup, and local
install/uninstall behavior. It does not replace testing the unsigned installer on separate
Windows computers or manually exercising a large real-part batch while rapidly changing tree
selection. The 100%/150%/200% DPI, 8-18 point font, Compact/Comfortable, theme, multi-monitor
restore, and pointer-interaction passes remain in `documentation/UI_VALIDATION_CHECKLIST.md`.
