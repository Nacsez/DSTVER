# Bundled Runtime Licenses

This directory contains license and attribution text for dependencies redistributed in the
offline DSTVER package. Files committed here are tied to the locked source dependency versions.
The release pipeline also copies exact legal files from the restored .NET runtime and GLFW
packages, then writes `THIRD_PARTY_LICENSES.sha256` over the complete directory.

Do not remove or replace these files without updating `THIRD_PARTY_NOTICES.md`, the locked
package graph, and release-layout validation.
