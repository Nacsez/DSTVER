# November 19, 2026 desktop platform validation

Base source is the PR #17 merge `b812abf`. The maintenance branch replaces .NET 8 with SDK
10.0.404 and the 10.0.15 .NET and Windows Desktop runtimes. WinForms, OpenTK 4.9.4 and GLControl
4.0.2 remain the application platform. Native GLFW is supplied by OpenTK.redist.glfw 3.5.1.71,
and AntdUI is 2.4.19. The product continues to carry the existing beta.7 development version.
[Accepted scope and architecture](../architecture/ADR-0009-visual-exchange-and-platform.md)

## Display and exchange

The pre-migration and .NET 10 exports had identical SHA-256 values in both formats. FreeCAD
1.0.2, revision 39319, independently loaded the faceted STEP with its Part reader and the STL
with its Mesh reader. Each STEP had one valid closed solid and shell. Each STL had one closed
connected component. The source manifest's triangle count matched the STL and STEP face counts.

| Part | Bounds in millimetres | Faces per file | STL SHA-256 | STEP SHA-256 |
| --- | --- | ---: | --- | --- |
| HEB400 | 300 x 400 x 2000 | 15,606 | `56723961eb1b91579aad7620dfa6861fdd9fc85cde4967991825922f6cb00e3f` | `a58558745dc4f3898b83aca422d082bbe9d31cea034e5b50848e736a023e5f21` |
| Countersunk plate | 762 x 448.21 x 12.7 | 732 | `69e324411970079b0eaca08a0d800a6b584475462252cf016fd2eea152ae6b87` | `00ee0bf2915c3f8f586ca49daf26ac5c7aadcce24285eb4a0c8f2cb7328c2f70` |

The consumer output and JSON are under ignored `artifacts/toolchain/consumer/`. The connected
direct and transitive advisory query for both projects used a fresh NuGet HTTP cache. It
returned no listed vulnerabilities. Its JSON is under `artifacts/toolchain/nuget-audit.json`.

## Local build and graphics results

The final connected Release run at the packaged commit passed 1,115 of 1,115 tests, including
the local NC1 fixtures, with zero build warnings or errors in 173.05 seconds. Run
`20261119-010138-099-p43724-206dcd3c` used `-VerifyOpenGl -AppStartSeconds 8`. The summary
SHA-256 is `f213043457ba94e9159ec924c58b854f9a902caab68721110f768143ae7cef92`. On an NVIDIA GeForce RTX 4060 Ti with driver 596.49 the
application received OpenGL 4.6 Core and GLSL 4.60, a 24-bit depth buffer, and swapped a
1,936 x 1,244 frame with `NoError`. A separate test requested unsupported OpenGL 9.9 before the
same viewport control created its handle. The driver rejected it, the production retry selected
3.3 Core, and the app presented a 1,640 x 1,234 frame with a 24-bit depth buffer and `NoError`.
The test used the same GPU. Older physical GPUs still need target-machine coverage.

The initial run exposed a regression in AntdUI selection index handling. Import and the footer
now read bound records. The live form tests cover the first alias row and the first and last
rows of a sorted multi-selection. Missing SDK and native process-start diagnostics also passed
the validation runner's failure-evidence self-test.

The GPU read-back also exercised the normal NC1 drop and background processing path. After import,
each context uploaded the 15,606-triangle HEB400 and changed 176,484 RGB pixels in the central
half-width/half-height region of a 1,640 x 1,234 viewport relative to the empty workspace.
The final GL error state was clear in both cases. Matching counts are a smoke check of rendered
content. The full visual feature review remains a separate acceptance step. The local probe and
both result files are under `artifacts/toolchain/fallback-probe/`.

## Distribution verification

Source `a1307be957cc3def43ca0e3b630b9d8f3ce0420e` was packaged in a clean detached worktree.
The connected package run passed 1,029 of 1,029 redistributable tests. The two runtime entries
in `DSTVER.runtimeconfig.json` are `Microsoft.NETCore.App` and `Microsoft.WindowsDesktop.App`,
both 10.0.15. A separate negative run supplied 10.0.0 and the layout validator rejected
each mismatch. The 342-file payload passed license, icon, Help, source-exclusion and hash checks.

| Local beta.7 artifact | Bytes | SHA-256 |
| --- | ---: | --- |
| Windows x64 offline installer | 39,010,116 | `e7f7b96a8408ff7c9a77fe53c4413fcef4a6a53fae7ec4c5b5e1caa38579b04e` |
| Portable ZIP | 53,538,211 | `e4cdbea6793884049d0499f91583b5e291d9cf113e0d4edde8136dc9f0e421cd` |

The compiler came from the publisher's 7.1.1 x64 installer, SHA-256
`8a5a6711c3766a6e5fb74f280ba0e3551e719ce94538d901fdbd1f8f9920b3f0`, provisioned in
portable mode. The packaged application started. The disposable per-user install, start, silent
uninstall, registry cleanup and Start menu cleanup passed. An extracted copy of the ZIP rendered
on 4.6 Core with both shared-runtime environment paths set to a nonexistent location. Its log
reported runtime 10.0.15. The development installer is unsigned.

Raw package evidence is under
`artifacts/release/DSTVER-0.1.0-beta.7-win-x64-20261119-005825-628/`. The evidence includes
the release manifest, both distribution hashes, layout result, and the installer logs.
The redistributable validation summary SHA-256 is
`c1055e1a99a972c3b6f1daab64126fc1bd644a76eaf21e1d840548bf8d9f545e`.
The workbook Debug entry point built warning-free and rendered on 4.6 Core. The standalone
fixture diagnostic and icon builder both built warning-free and ran against isolated inputs
or outputs. The final documentation, Help and release-configuration test selection passed 14/14.

## Remaining qualification

Run the hosted Windows workflows on the selected integration commit. Review the feature and
workflow matrix with the maintainer, test a clean offline Windows installation and an upgrade
from the preceding installer, sample other GPU vendors and DPI settings, and visually inspect
shaded exports in the agreed CAD viewers. At publication, apply signing, SBOM, checksum,
support and provenance requirements to the exact distribution bytes. [Release policy](../../RELEASE_POLICY.md)
