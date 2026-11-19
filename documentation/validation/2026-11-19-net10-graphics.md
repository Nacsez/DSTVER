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

The connected Release runner passed 1,115 of 1,115 tests, including the local NC1 fixtures,
with zero build warnings or errors. Run `20261119-005208-838-p15668-4b090493` used
`-VerifyOpenGl -AppStartSeconds 8`. On an NVIDIA GeForce RTX 4060 Ti with driver 596.49 the
application received OpenGL 4.6 Core and GLSL 4.60, a 24-bit depth buffer, and swapped a
1,936 x 1,244 frame with `NoError`. A separate test requested unsupported OpenGL 9.9 before the
same viewport control created its handle. The driver rejected it, the production retry selected
3.3 Core, and the app presented a 1,640 x 1,234 frame with a 24-bit depth buffer and `NoError`.
The test used the same GPU. Older physical GPUs still need target-machine coverage.

The initial run exposed a regression in AntdUI selection index handling. Import and the footer
now read bound records. The live form tests cover the first alias row and the first and last
rows of a sorted multi-selection. Missing SDK and native process-start diagnostics also passed
the validation runner's failure-evidence self-test.
