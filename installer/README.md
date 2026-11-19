# DSTVER Installer

The installer consumes the validated `win-x64` self-contained publish directory. It never
downloads application files or the .NET runtime on the target computer.

The validated payload includes the Apache-2.0 project `LICENSE`, project `NOTICE`, dependency
inventory, and a SHA-256-manifested `THIRD_PARTY_LICENSES` directory assembled from locked
repository notices and exact restored runtime-package legal files.

Use the release orchestrator from the repository root:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\release\Build-Release.ps1 -Version 0.1.0-beta.7
```

Release candidates normally require a clean Git worktree. `-AllowDirty` exists only for local
integration packages and records the dirty state in the release manifest.

The installer defaults to a per-user installation. Its **Install mode** page permits an
administrator to select an all-users installation. Silent automation can select the mode with
Inno Setup's `/CURRENTUSER` or `/ALLUSERS` switch.

## Graphics prerequisite

DSTVER requests OpenGL 4.6 Core and retries 3.3 Core on older drivers. Setup displays `OPENGL_PREREQUISITE.txt` before it
copies files and offers an unchecked option to open Windows Update afterward. Setup does not try
to identify, download, or silently replace display drivers.

## Signing

The beta installer is intentionally unsigned. Windows can display an Unknown publisher or
SmartScreen warning. Future signing can be inserted after installer compilation and before
checksums are generated; the payload and install logic do not need to change.

## Uninstall behavior

Uninstall removes program files, shortcuts, and installer-owned registry values. User settings
under `%LOCALAPPDATA%\DSTVER` are preserved so upgrades and reinstalls retain preferences.
