# ADR-0009. Visual exchange and the supported desktop platform

Accepted November 19, 2026.

## Product decision

DSTVER organizes and visualizes DSTV/NC1 source. Reasonable agreement with the source
and the processed model is the accuracy target for the viewport, STL, and faceted STEP.
Manufacturing certification, toolpaths, machine control, and editable analytic CAD exchange
are outside product scope. This decision supersedes the fabrication promotion plan in
ADR-0001 and adopts the immutable display mesh in ADR-0002 as the long-term exchange model.

Keep source identity, per-operation disclosure, millimetre scale, and the closed-manifold
preflight before writing either format. A nominal loading preview cannot be exported. A partial
processed model may be exported when it passes preflight and the report identifies omitted
operations. Existing canonical geometry and validation tolerances remain useful implementation
tools. A publication candidate needs representative visual comparisons and independent import of
the shipped exchange formats. The maintainer will select the supported feature and workflow
matrix in a subsequent review.

## Desktop platform

Use .NET 10 LTS Windows Forms on supported Windows x64 installations. The exact SDK is in
`global.json` and the application, tests and publisher inherit their target from
`Directory.Build.props`. Maintain one OpenTK 4 renderer using the OpenGL core-profile binding.
Request OpenGL 4.6 Core, retry 3.3 Core when GLFW reports the requested version unavailable, and
keep shaders and rendering operations compatible with the 3.3 floor. An unavailable driver
or other initialization failure retains its own diagnostic. Rendering stays on the UI thread
and both exports continue to consume managed geometry without a GPU dependency.

Use stable NuGet components with lock files. The native GLFW library travels with each
self-contained distribution. The workstation supplies the graphics driver. The release builder
checks both Microsoft runtime versions in the payload against the SDK's servicing version.
Maintainers should review Microsoft's monthly servicing release and upstream advisories, refresh
the pin and locks together, rerun the graphics, export and installer checks, and rebuild and
redistribute supported bundles when they contain an affected runtime. The .NET 10 support
window ends November 14, 2028. Plan its successor before that date.
[Microsoft support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)
and [GLFW context creation](https://www.glfw.org/docs/latest/window_guide.html#window_hints_ctx).

## Alternatives considered

Requiring 4.6 for every workstation would exclude working 3.3 drivers without improving the
current display or exports. A new CAD kernel would add a native dependency to pursue a product
goal the maintainer has retired. The managed mesh and existing Windows Forms interaction
contracts support the intended release.
