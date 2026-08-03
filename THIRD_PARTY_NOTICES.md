# Third-Party Notices

This development tree consumes the following direct NuGet packages. License expressions and
project links were read from the locked package manifests in the local NuGet cache.

| Package | Locked version | Use | License |
| --- | --- | --- | --- |
| AntdUI | 2.4.3 | Modern WinForms controls, menus, messages, and modal surfaces | Apache-2.0 |
| LibTessDotNet | 1.1.15 | Runtime tessellation used by legacy geometry | MIT |
| OpenTK | 4.9.4 | Runtime OpenGL/windowing bindings | MIT |
| OpenTK.GLControl | 4.0.2 | Runtime WinForms GL control | MIT |
| OpenTK.Mathematics | 4.9.4 | Runtime math support | MIT |
| coverlet.collector | 6.0.2 | Test coverage collector | MIT |
| Microsoft.NET.Test.Sdk | 17.12.0 | Test infrastructure | MIT |
| xunit | 2.9.2 | Test framework | Apache-2.0 |
| xunit.runner.visualstudio | 2.8.2 | Test runner | Apache-2.0 |

Project pages:

- AntdUI: <https://github.com/AntdUI/AntdUI>
- LibTessDotNet: <https://github.com/speps/LibTessDotNet>
- OpenTK: <https://github.com/opentk/opentk>
- OpenTK GLControl: <https://github.com/opentk/GLControl>
- coverlet: <https://github.com/coverlet-coverage/coverlet>
- Microsoft VSTest: <https://github.com/microsoft/vstest>
- xUnit.net: <https://github.com/xunit/xunit>

The command surface embeds only the required 24 px regular SVG paths from Microsoft
Fluent UI System Icons. They are tinted at runtime from DSTVER theme tokens and are
distributed under the MIT license.

- Fluent UI System Icons: <https://github.com/microsoft/fluentui-system-icons>
- Fluent UI System Icons license: <https://github.com/microsoft/fluentui-system-icons/blob/main/LICENSE>

Transitive packages and their exact hashes are recorded in `packages.lock.json` files. This
document is not a substitute for the release SBOM or bundled license texts. Before publishing
an artifact, regenerate the dependency inventory from locked restore, verify current licenses
and advisories, include required notices/license copies, and tie them to the artifact checksum.
