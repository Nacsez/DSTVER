# Third-Party Notices

DSTVER is licensed under Apache-2.0. This notice inventories third-party components used by
the project; those components remain under their respective licenses.

## Components shipped in the offline Windows package

| Component | Locked/resolved version | Use | License or notice |
| --- | --- | --- | --- |
| AntdUI | 2.4.19 | Modern WinForms controls, menus, messages, and modal surfaces | Apache-2.0; package author Tom, Copyright © Tom 2024-2030 |
| LibTessDotNet | 1.1.15 | Runtime tessellation used by legacy geometry | NuGet expression: MIT; upstream source notice: SGI Free Software License B 2.0 |
| OpenTK.Core, OpenTK.Graphics, OpenTK.Windowing.Common, OpenTK.Windowing.Desktop, OpenTK.Windowing.GraphicsLibraryFramework | 4.9.4 | Runtime OpenGL/windowing bindings | MIT, plus the bundled OpenEXR notice |
| OpenTK.GLControl | 4.0.2 | Runtime WinForms GL control | MIT; Copyright (c) 2025 Team OpenTK |
| OpenTK.Mathematics | 4.9.4 | Runtime math support | MIT, plus the bundled OpenEXR notice |
| OpenTK.redist.glfw | 3.5.1.71 | Native `glfw3.dll` used by OpenTK | zlib/libpng license in package `COPYING.md` |
| Microsoft .NET and Windows Desktop runtime | 10.0 servicing version selected by the pinned SDK | Self-contained runtime and WinForms framework | MIT and the .NET third-party notices |

Project pages:

- AntdUI package source: <https://gitee.com/AntdUI/AntdUI>
- AntdUI GitHub mirror: <https://github.com/AntdUI/AntdUI>
- LibTessDotNet: <https://github.com/speps/LibTessDotNet>
- OpenTK: <https://github.com/opentk/opentk>
- OpenTK GLControl: <https://github.com/opentk/GLControl>
- GLFW: <https://www.glfw.org/>
- .NET: <https://github.com/dotnet/runtime>

The release pipeline builds `THIRD_PARTY_LICENSES` from two auditable sources:

1. version-tied upstream notices committed in `THIRD_PARTY_LICENSES`; and
2. exact legal files copied from the restored GLFW, .NET runtime, and Windows Desktop runtime
   package directories selected by `obj/project.assets.json`.

It also copies the Apache-2.0 text for AntdUI and writes
`THIRD_PARTY_LICENSES/THIRD_PARTY_LICENSES.sha256`. Release-layout validation fails if any
required legal file is absent, empty, or does not match that manifest.

## Build and test dependencies not shipped as application libraries

| Package | Locked version | Use | License |
| --- | --- | --- | --- |
| coverlet.collector | 10.1.1 | Test coverage collector | MIT |
| Microsoft.NET.Test.Sdk | 18.12.0 | Test infrastructure | MIT |
| xunit | 2.9.3 | Test framework | Apache-2.0 |
| xunit.runner.visualstudio | 4.0.1 | Test runner | Apache-2.0 |

Project pages:

- coverlet: <https://github.com/coverlet-coverage/coverlet>
- Microsoft VSTest: <https://github.com/microsoft/vstest>
- xUnit.net: <https://github.com/xunit/xunit>

The PNG command icons, previews, and application icon are DSTVER project assets, not Fluent UI
System Icons. Their provenance and update gate are recorded in
`documentation/ASSET_PROVENANCE.md`; reviewed PNG hashes are pinned in
`Resources/BrandIcons/ASSET_MANIFEST.sha256`.

Transitive package identities and exact content hashes are recorded in `packages.lock.json`
files. Any dependency change must update this inventory, its applicable license material, and
the release legal-payload validation in the same change.
