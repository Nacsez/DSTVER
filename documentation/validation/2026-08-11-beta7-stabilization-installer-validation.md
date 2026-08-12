# DSTVER 0.1.0-beta.7 stabilization and installer validation

Date: 2026-08-11

## Outcome

The consolidated beta.7 source and its offline Windows installer passed the applicable automated
gates. This pass also made the active stabilization direction explicit: stale branches, dated
audits, and older screenshots are historical evidence, while the checked-in design contract,
current implementation, and passing regression tests are the baseline. Protected UI surfaces are
to be refined incrementally rather than replaced wholesale.

This is a development/test package. It is not a signed publication release, no `v*` tag was
created, and the generated binaries remain ignored local artifacts rather than Git content.

## Source identity

- Source commit: `e55688fb028b68c39d165493a49af6a041090548`
- Source branch: `agent/ui-polish-english-dstv-icons`
- Source worktree at package time: clean
- Version: `0.1.0-beta.7`
- Executable product version:
  `0.1.0-beta.7+e55688fb028b68c39d165493a49af6a041090548`
- SDK: .NET `8.0.422`
- Installer compiler: Inno Setup `6.7.0`

Any later commit that records this evidence is documentation-only; the manifest and executable
version keep the packaged source identity unambiguous.

## Validation evidence

| Gate | Result |
| --- | --- |
| Focused guidance and release-configuration gate | 12/12 passed |
| Complete Release test assembly | 902/902 passed |
| Connected NuGet vulnerability audit | Passed |
| Release build with warnings as errors | Passed, zero warnings and zero errors |
| Source application startup | Passed the five-second bounded smoke with verified cleanup |
| Release redistributable slice (`FixtureSource!=Local`) | 819/819 passed |
| Self-contained published startup | Passed the five-second bounded smoke |
| Payload/legal/icon/Help/hash layout | Passed, 538 files / 178,928,755 bytes |
| Inno install/start/uninstall smoke | Passed; registry and Start Menu cleanup confirmed |

The focused gate was run from the repository root with:

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" test .\tests\DSTVER.Tests\DSTVER.Tests.csproj `
  -c Release --no-restore `
  --filter 'FullyQualifiedName~DocumentationGuidanceTests|FullyQualifiedName~ReleaseConfigurationTests'
```

Its console result was 12 passed, zero failed, and zero skipped. The complete and redistributable
runs below retain machine-readable summaries and TRX evidence.

Complete Release summary:

`artifacts/validation/20260811-225229-047-p50700-a715a48a/summary.json`

Release pipeline summary:

`artifacts/release/DSTVER-0.1.0-beta.7-win-x64-20260811-225542-209/validation/20260811-225542-734-p45568-1f289d66/summary.json`

Installer smoke summary:

`artifacts/release/DSTVER-0.1.0-beta.7-win-x64-20260811-225542-209/installer-smoke/20260811-225702-601-p44428-341a08e8/summary.json`

The installer smoke used a disposable current-user installation, launched the installed
application for five seconds, uninstalled it, and confirmed that the application executable,
installer registry key, and Start Menu entry were removed.

## Package identity

The package is self-contained and does not download the application or .NET runtime during Setup.
Windows 10 or later on x64 and an OpenGL 3.3-capable display driver remain prerequisites; the
installer may direct the user to Windows Update for a driver update.

| Artifact | Bytes | SHA-256 |
| --- | ---: | --- |
| `DSTVER-0.1.0-beta.7-win-x64-setup.exe` | 52,310,226 | `9a6793b455efffe1b8d775a37e36ff1bcc49e01451d084991c43dcdf98d13e2d` |
| `DSTVER-0.1.0-beta.7-win-x64-portable.zip` | 73,329,647 | `bf8edeedb52be7f419b5030bb5637de0b9a4cbc0ec148ae7dd8538f7e40bde72` |

Release directory:

`artifacts/release/DSTVER-0.1.0-beta.7-win-x64-20260811-225542-209/`

Evidence-file SHA-256 values:

| Evidence | SHA-256 |
| --- | --- |
| Complete Release `summary.json` | `0aaa6cd01eb009ab53e100677e8dc2887b488050313b61ed93f7edf5d106aea1` |
| Release-pipeline `summary.json` | `827b4678cac6b66ac6a302d6c57db3cddc7eabb81b99119b23bdb4831e4838fb` |
| `layout-validation.json` | `0edc805f6514838e11cb8408eb601a906ecde8c8a700d62581606a2ded971b18` |
| Installer-smoke `summary.json` | `a92d169752cb5a1d88153519a9cc8ab958a5113db726a28d6595c5cc160668b6` |
| `release-manifest.json` | `b5e5c652c3dab36c599df511bfa721f1bbb0e552b5fd2fb4f378c5432809ce2d` |

## Remote publication and CI

The reviewed consolidation was published through PR
[#15](https://github.com/Nacsez/DSTVER/pull/15), not by replacing remote history. GitHub CI first
identified an environment-dependent Settings test: Windows correctly clamped the preferred
`1290 x 1020` client area on the smaller hosted-runner display, while the test incorrectly required
that preferred size to fit every working area. Commit
`94c3efffe6da6f1d100b27a18484134aaa57eb95` corrected the test only. It retains the exact preferred
logical size assertion, permits the platform's working-area clamp, and enforces the calculated
responsive minimum so an accidentally tiny dialog still fails.

Replacement GitHub CI run `31559455078` passed locked restore, zero-warning Debug and Release
builds, and **819/819** redistributable tests. PR #15 was then merged normally as
`3d7a60c8fae64ff69ac5099de267405e8ab418d0`. The reviewed head is that merge commit's second
parent and has an identical tree; no squash, rebase, or force-push hid the development history.
The test-only correction does not alter the beta.7 executable or the installer hashes above.

## Remaining hands-on checks

Automated validation does not replace the documented DPI/font/density/theme matrix, real OpenGL
driver coverage, mouse/touchpad gesture checks, or installation on a separate offline test
computer. Those remain test-program gates rather than failures in this beta.7 package. In
particular, verify Workspace Parts group operations, the four surface modes with Overlay on and
off, panel arrows, the Faces caret, responsive dialogs, and clean launch/uninstall on target
hardware before treating this package as a production candidate.
