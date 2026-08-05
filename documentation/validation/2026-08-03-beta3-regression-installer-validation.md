# DSTVER 0.1.0-beta.3 regression and installer validation

Validation date: 2026-08-03  
Source commit: `a924ec94bcff613f759825b016541a64250e3b79`  
Source branch: `integration/beta2-icons`  
Worktree at build time: clean

## Scope

This candidate restores and regression-protects:

- vertically centered command icon/text content at supported icon and font sizes;
- persistent Overlay and Reprocess artwork across normal, hover, toggled, enabled, and
  disabled states;
- unmodified click-drag selection of contiguous Parts List rows without replacing native
  Ctrl/Shift or keyboard selection;
- the direct `NOT PROCESSED`, `PROCESSING`, `PROCESSED`, and `PROCESSING ERROR` presentation
  vocabulary, including fail-closed persistence after a worker failure;
- independently selectable Theme, black, white, light/dark gray, and light/dark blue viewport
  backgrounds, including migration of legacy color names; and
- beta release defaults and a fail-closed executable product-version check in payload layout
  validation.

Internal fidelity enums, diagnostic identifiers, and serialized export compatibility markers
remain unchanged. They continue to support export safety and existing machine consumers without
appearing as current lifecycle labels.

## Command

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File `
  .\tools\release\Build-Release.ps1 -Version 0.1.0-beta.3
```

The build used .NET SDK 8.0.422 and Inno Setup 6. The local ignored evidence directory is:

```text
artifacts/release/DSTVER-0.1.0-beta.3-win-x64-20260803-091407-933/
```

## Automated result

Status: **passed**.

- Connected NuGet advisory audit and locked restore passed.
- Warnings-as-errors Release build passed with zero warnings and zero errors.
- All 411 redistributable tests passed; zero failed and zero were skipped.
- Source-built and self-contained published applications each remained alive for the required
  five-second startup window and were terminated intentionally.
- Payload validation passed for 532 files, required native/runtime components, reviewed command
  PNG hashes, project and third-party legal files, and nested SHA-256 manifests.
- Executable product version `0.1.0-beta.3+a924ec94bcff613f759825b016541a64250e3b79`
  passed the requested-version gate.
- Inno Setup installed the package into a disposable per-user path, the installed application
  started, and silent uninstall removed the application, registry key, and Start Menu entry.
- Authenticode status is `NotSigned`, as intentionally documented for this beta stage.

Installer:

```text
DSTVER-0.1.0-beta.3-win-x64-setup.exe
52,213,428 bytes
SHA-256 7810972272ff3a25302a7d16b3b053e46050a58422e2889de78e6cd91a56d1aa
```

Portable comparison package:

```text
DSTVER-0.1.0-beta.3-win-x64-portable.zip
73,206,378 bytes
SHA-256 5ccd1cd263d0d7b115e309519af06532c87b7af49e79cadc927c51b78ce869e2
```

## Remaining external validation

The automated gate proves repeatable build, payload integrity, startup, and local
install/uninstall behavior. It does not replace testing the unsigned installer on separate clean
Windows computers or manually exercising the DPI/theme/font/icon-mode and pointer-interaction
matrix in `documentation/UI_VALIDATION_CHECKLIST.md`.
