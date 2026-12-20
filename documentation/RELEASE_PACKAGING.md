# Release Packaging and Offline Installation

Last updated: 2026-12-19

## Supported package

The supported package is a Windows x64 Inno Setup executable containing a .NET 10 LTS
self-contained folder publish. The target computer does not need a separately installed .NET
runtime and Setup performs no application download.

DSTVER requires Windows x64 and an OpenGL 3.3 Core-capable display driver. Setup presents that
minimum before installation. The renderer first requests 4.6 Core, with 3.3 Core as the fallback.
Setup displays the graphics guidance and offers an unchecked shortcut to Windows Update. Display
driver installation is outside the application payload and must follow the target organization's
normal Windows or GPU-vendor update policy.

## Local development/test package

Install the SDK pinned in `global.json`. Local builds and CI can provision the same
portable Inno Setup compiler, pinned by installer SHA-256, and pass its path explicitly:

```powershell
$compiler = .\tools\release\Get-InnoCompiler.ps1
.\tools\release\Build-Release.ps1 -Version 1.0.0 -InnoCompilerPath $compiler
```

The package orchestrator fails closed when the Git worktree is dirty. For a local integration
package that is intentionally built from uncommitted work, use:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\release\Build-Release.ps1 -Version 1.0.0 -AllowDirty
```

The dirty state and source commit are recorded in `release-manifest.json`. Such a package is not
an immutable publication release candidate. Even a clean package remains a development/test
package until every gate in `RELEASE_POLICY.md` is complete against that exact artifact set.

The orchestrator performs:

1. clean-worktree and toolchain checks;
2. locked restore, warnings-as-errors Release build, redistributable tests, and source startup
   smoke through the canonical validation runner;
3. `win-x64` self-contained publish using the checked-in publish profile;
4. required-content, native-library, legal-notice and hash validation, including both bundled Microsoft runtime versions against the servicing level supplied by the pinned SDK;
5. five-second published-application startup smoke;
6. portable ZIP and Inno Setup compilation;
7. silent disposable install, installed-application startup, and silent uninstall smoke;
8. final checksums and machine-readable release manifest generation.

Evidence and artifacts are retained under `artifacts/release/`. Each run uses a timestamped
directory so evidence from an earlier run is not overwritten.

## Continuous delivery

`.github/workflows/release-candidate.yml` runs on manual dispatch and tags named `v*`. It installs
the pinned SDK and Inno Setup compiler, executes the same repository-local orchestrator, and
retains the installer plus validation evidence as an Actions artifact for 30 days.

Public builds require GitHub installer attestation. Private personal repositories cannot issue
attestations, so the workflow skips just that step there. Private organization builds require
an eligible GitHub plan. An attestation covers the exact installer produced by that run. It
does not attest a separate local build or replace Windows code signing.

Before making a repository public, check both author and committer identities, tagger metadata,
historical build products, workflow logs and release assets. Use your GitHub handle and GitHub
noreply address for clone-local Git configuration when appropriate. Preserve contributor credits
and licensing in the distribution. Keep recovery bundles and historical commit maps private.
After a history rewrite, start new work from a fresh clone to avoid restoring retired history.

The workflow deliberately does not create a GitHub Release or by itself promote its output to a
publication release candidate. Publication remains a separate, explicit maintainer decision
under `RELEASE_POLICY.md`.

## Output contract

A successful run produces:

- `DSTVER-<version>-win-x64-setup.exe` — offline installer;
- `DSTVER-<version>-win-x64-portable.zip` — secondary diagnostic/portable package;
- `SHA256SUMS.txt` — distribution hashes;
- `release-manifest.json` — version, source, toolchain, package hashes, and smoke status;
- `layout-validation.json` — payload validation result;
- publish, Inno compiler, canonical validation, install, and uninstall logs.

The installed payload also contains `LICENSE`, `NOTICE`, `THIRD_PARTY_NOTICES.md`, and a
`THIRD_PARTY_LICENSES` directory. The latter combines version-tied repository notices with exact
legal files from the restored GLFW and self-contained .NET runtime packages and includes its own
SHA-256 manifest.

The installer contains `DSTVER-PAYLOAD.sha256`, allowing the unpacked payload used to compile
Setup to be audited independently.

## Installation behavior

Interactive Setup defaults to a per-user installation and permits an administrator to select an
all-users installation. Automation can use:

```powershell
.\DSTVER-1.0.0-win-x64-setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CURRENTUSER /LOG=dstver-install.log
```

Use `/ALLUSERS` for a machine-wide installation from an elevated process. Installer and
uninstaller logs should be retained when diagnosing a target-computer failure.

Uninstall removes installer-owned application files, shortcuts, and registry metadata. It
preserves `%LOCALAPPDATA%\DSTVER` settings by design.

## Unsigned beta warning

The installer and application are currently unsigned. Windows can display **Unknown publisher**
or a SmartScreen warning. Testers should verify `SHA256SUMS.txt` and obtain packages only through
the project-controlled distribution channel. Do not disable SmartScreen globally.

Signing can be added after Inno compilation and before final hashing without changing the
payload or installation design.
