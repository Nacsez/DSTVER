# Workspace panel and face-navigation validation

Validation date: 2026-08-11

Reviewed integration parent: `869853d89e8ee718613a516f064957ff29bf6d7e`

Implementation commit: `53b91ed86f4b24d964943842cc14f8cbac272eb6`

Candidate branch: `agent/workspace-panel-redesign`

No installer, release tag, pull request, remote branch, or publication artifact was created by
this pass. The local Release executable is
`bin/Release/net8.0-windows/DSTVER.exe`; the validation logs remain ignored by Git.

## Implemented workspace contract

- The timestamp-only Import Queue was removed and Workspace Parts now owns the complete left-pane
  height. The internal keyed processing queue, batch-progress ledger, generation guards, retained
  geometry, and footer progress remain intact.
- Compact checked L/R utilities immediately before Help fully hide or restore Workspace Parts and
  the inspector. Hidden panes leave no unexplained edge rail. Visibility and last useful expanded
  widths round-trip through the versioned workspace layout and are safely scaled/clamped by DPI.
- The inspector now contains Header Info and DSTV only. Screenshot, STL, and STEP remain command-
  bar actions; persisted folder, file type, and naming preferences remain under Settings > Export.
- A Faces dropdown between Reset View and Render Mode exposes Top, Bottom, Left, Right, Front, and
  Back. Both the ribbon and viewport context menu dispatch the same hidden commands and canonical
  camera method, preserving target and zoom.
- L/R use descriptive accessibility names, dynamic show/hide tooltips, and meaningful Command
  Search labels while keeping the compact one-letter ribbon captions. Workspace utilities and the
  Primary Faces command are excluded from normal overflow.
- Repeated command-bar rendering now disposes replaced buttons, separators, and dropdown menus,
  detaches old ToolTips, and clears stale More-menu state synchronously.

The durable product decision and regression contract are recorded in
[`ADR-0007`](../architecture/ADR-0007-workspace-surface-and-navigation-commands.md).

## Review findings corrected during validation

The initial panel implementation enabled AntdUI splitter collapse arrows. Regression tests and
runtime metadata inspection showed that AntdUI represents this state independently from
WinForms' `Panel1Collapsed`/`Panel2Collapsed`, leaves an approximately 25-pixel rail, and stores a
nested center-distance ratio that drifted when the outer pane changed width. Those arrows were a
new, unrequested duplicate control. The final implementation removes them and uses the requested
upper-right L/R controls with true WinForms panel collapse. This literally hides the pane,
reclaims all of its space, and makes width persistence deterministic.

A separate command-bar lifecycle review found that repeated theme/font renders removed controls
without disposing them and could briefly retain stale More-menu entries until deferred overflow
recalculation. The final implementation disposes the replaced controls and clears/hides the old
overflow state before rebuilding.

## Automated evidence

SDK: .NET `8.0.422`

### Focused regression gate

The final combined workspace, Faces, command-bar, command-palette, responsive-surface, Settings,
viewport-context, Help, and documentation filter passed **188/188** tests in Release. An
independent final review ran an overlapping 126-test subset, obtained **126/126**, and found no
remaining code or documentation blocker.

### Final canonical Release gate

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass `
  -File .\tools\validation\Invoke-BuildSmoke.ps1 `
  -Configuration Release
```

Evidence directory:
`artifacts/validation/20260811-172027-183-p47752-76f1e9e9/`

The machine-readable summary records:

- connected NuGet vulnerability auditing enabled;
- locked restore passed;
- warnings-as-errors Release build passed with zero warnings and errors;
- **784/784** tests passed;
- the application remained alive for five seconds; and
- intentional termination and descendant cleanup were verified.

Total duration: 167.36 seconds.

`summary.json` SHA-256:
`03342E5FE518673FEDA40BD0CD6F6FE862DC28BD55B3D37BEEB260C804277735`.

Two earlier direct full-suite attempts were not test failures. The first encountered a Windows
copy lock while an independent review testhost used the same Release output; that process was
stopped. The second used a 120-second shell limit, shorter than the suite's final 156.03-second
test phase. The canonical bounded runner above used the repository's 1,800-second budget and is
the authoritative complete result.

## Manual viewport checks still required

Automated tests do not claim framebuffer, native pointer, monitor-transition, or human visual
behavior. Before treating this pass as visually accepted:

1. Exercise L only, R only, both hidden, and both visible. Confirm no edge rail remains and the
   viewport expands cleanly without changing selection, camera, render mode, Overlay, or retained
   processing state.
2. Drag both widths, hide/show in both orders, close with each panel hidden, reopen, and verify the
   saved widths and visibility. Repeat at 8/18 pt, Compact/Comfortable, Light/Dark, representative
   DPI levels, and a narrow window.
3. Load several parts and confirm the full-height Workspace Parts list remains responsive while
   footer processing continues and completed parts still reuse retained results.
4. Open Faces from the ribbon and compare Top, Bottom, Left, Right, Front, and Back with the same
   viewport right-click commands. Confirm target and zoom remain fixed.
5. Confirm the inspector contains only Header Info and DSTV, while Screenshot, Export STL, Export
   STEP, and Settings > Export remain available and functional.

No customer fixture content or raw validation log is committed by this record.
