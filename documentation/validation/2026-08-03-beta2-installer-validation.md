# DSTVER 0.1.0-beta.2 installer validation

Validation date: 2026-08-03  
Source commit: `f94b439f582b1d800e312028712104cfcf8cc42b`  
Source branch: `integration/beta2-icons`  
Worktree at build time: clean

## Command

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File `
  .\tools\release\Build-Release.ps1 -Version 0.1.0-beta.2
```

The build used .NET SDK 8.0.422 and Inno Setup 6. The local evidence directory is ignored by
Git and retained at:

```text
artifacts/release/DSTVER-0.1.0-beta.2-win-x64-20260803-041349-310/
```

## Automated result

Status: **passed**.

- Locked restore and the connected NuGet advisory audit passed.
- The warnings-as-errors Release build passed with zero warnings and zero errors.
- All 385 redistributable tests passed; zero failed and zero were skipped.
- The source-built and published applications each remained alive for the required five-second
  startup window and were terminated intentionally with cleanup verified.
- The self-contained `win-x64` publish contains 532 files and was identified as an offline
  payload.
- Required runtime/native files, the complete reviewed command-PNG inventory, project legal
  files, third-party/runtime legal files, and their nested SHA-256 manifests passed validation.
- The Inno package installed into a disposable per-user path, the installed application started,
  and silent uninstall removed the installation, uninstall registry key, and Start Menu entry.
- The expected unsigned-package check reports `NotSigned`; signing is intentionally outside this
  beta test stage.

Installer:

```text
DSTVER-0.1.0-beta.2-win-x64-setup.exe
52,220,918 bytes
SHA-256 3208def71c65484569a4a6251dd2ba45c672d567d7b6d737ac4d60f467fc8b40
```

Portable comparison package:

```text
DSTVER-0.1.0-beta.2-win-x64-portable.zip
73,203,720 bytes
SHA-256 92c1075750156083c1e87e2195dbc24617829d292bfaf45a45339be5e465e6df
```

## Remaining external validation

The automated gate proves repeatable build, payload integrity, startup, and local
install/uninstall behavior. It does not replace testing the unsigned installer on separate clean
Windows computers or the manual DPI/theme/font/icon-mode matrix in
`documentation/UI_VALIDATION_CHECKLIST.md`.
