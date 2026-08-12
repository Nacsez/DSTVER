# Workspace selection and display-issue refinement validation

Validation date: 2026-08-11

Reviewed workspace parent: `e5ce28d1506bb03f21a66cef57fa4b6036543441`

Implementation commit: `41c8f8e47205508058454e5eb6c5058143706907`

Candidate branch: `agent/ui-polish-english-dstv-icons`

No installer, release tag, pull request, remote push, or publication artifact was created by
this pass. The testable local Release executable is
`bin/Release/net8.0-windows/DSTVER.exe`; raw validation logs and build artifacts remain ignored
by Git.

## Implemented contract

- Ctrl/Shift action groups remain independent from the one viewport/inspector selection for the
  complete native pointer gesture. AntdUI mouse-up selection, right-click targeting, command
  focus transfer, and ribbon/context invocation can no longer collapse the group between
  selection and action.
- An unmodified click still selects and displays one part. Ctrl-click toggles individual action
  targets, Shift-click selects an anchored range, Ctrl-drag adds targets, right-click inside a
  group preserves it, and right-click outside deliberately retargets both concepts to one part.
- Workspace Parts orange is a focused **Display issue**, not a general parser, canonical,
  certification, or export warning. It appears only when no usable display geometry exists or
  the final display projection knows a visible source feature is absent or duplicated.
- User-visible issues are projected from the geometry actually bound to the viewport rather than
  merging parser, displayed-geometry, and canonical/export ledgers. Related repeated operation
  rows are grouped by result, code, and feature kind instead of producing dozens of repetitive
  warnings.
- Broad non-visual metadata and trailer diagnostics remain available in technical logs and
  export gates but do not make an otherwise usable part orange. The successful footer likewise
  omits internal blocking-count noise while structured diagnostic logging retains the counts.
- Visible SI/KO/PU markings use a separate immutable `DisplayedOverlaySourceLines` presentation
  ledger. That evidence keeps a visibly represented marking from becoming a Workspace warning,
  but it never changes solid/export `OperationAccounting`: STL/STEP disclosure still truthfully
  reports viewport overlays as excluded.
- Visible marking rows receive presentation coverage only when at least one text or contour
  marking polyline was actually generated. Rejected or unmapped markings remain genuine display
  issues. Recovered non-plate geometry continues to credit only operations physically present in
  the solid; omitted AK/IK contours remain source-linked issues.
- Installed Help and normative guidance now distinguish the HUD/footer `PROCESSING ERROR`
  lifecycle state from the separate Workspace Parts `DISPLAY ISSUE` override, use neutral
  visual-reference language, and preserve the **View Blockers** discovery path.

The durable interaction/status decision remains in
[`ADR-0008`](../architecture/ADR-0008-workspace-parts-action-selection-and-status.md). The
selection-independent worker and cache ownership contract remains in
[`ADR-0004`](../architecture/ADR-0004-selection-independent-part-processing.md).

## Review findings corrected before the final gate

Native input review established that AntdUI 2.4.3 can finalize its active item on mouse-up.
Suppressing selection only during mouse-down allowed a completed modifier click to briefly select
the hit row, invoke MainForm's ordinary-selection path, and replace the action group. The final
implementation protects and restores the display item through the matching mouse-up, including
right-click context handling and subsequent command focus.

The first status projection merged three ledgers and made one successfully presented source
operation appear blocked more than once. It also treated broad parser/header evidence as a visual
failure. The final projection uses displayed geometry and presentation coverage only; retained
technical evidence is counted and logged but is not promoted to an orange row without a concrete
presentation effect.

A final independent review caught that the initial marking-coverage correction had reused the
solid `PreviewApplied` ledger even though markings are viewport overlays excluded from export.
The final implementation separates overlay presentation coverage from solid operation
accounting, increments the in-session geometry cache schema, and adds regressions proving both
the green Workspace status and truthful export omission can coexist. The same review prompted
explicit Help language for the lifecycle/display-issue distinction. A second independent review
found no remaining concrete defect.

## Automated evidence

SDK: .NET `8.0.422`

### Focused regression gate

The final selection, display-issue projection, marking/export-accounting, non-plate recovery,
Help, UI contract, and documentation filter passed **146/146** Release tests. It includes real
Win32 mouse-down/mouse-up Ctrl and Shift gestures, group-preserving right-clicks, command-focus
handoff, non-visual metadata/trailer cases, visible and rejected marking cases, representative
plate/I/U fixtures, and preview-export contract coverage.

### Final canonical Release gate

```powershell
$env:DSTVER_DOTNET_PATH="$env:USERPROFILE\.dotnet\dotnet.exe"
powershell.exe -NoProfile -ExecutionPolicy Bypass `
  -File .\tools\validation\Invoke-BuildSmoke.ps1 `
  -Configuration Release
```

Evidence directory:
`artifacts/validation/20260811-222244-928-p49440-4538ab0f/`

The machine-readable summary records:

- the user-local .NET `8.0.422` SDK host;
- connected NuGet vulnerability auditing enabled;
- locked restore passed;
- warnings-as-errors Release build passed with zero warnings and errors;
- **901/901** tests passed;
- the application remained alive for five seconds; and
- intentional termination and descendant cleanup were verified.

Total duration: 181.08 seconds.

`summary.json` SHA-256:
`965B4195F2DCE6751E61D1BC7F75B1C50EAA8D71AF6F3783E30D6F6C49E8049D`.

## Manual checks for the maintainer pass

Automated coverage cannot replace final pointer, viewport, monitor, and visual review. Before
accepting this pass:

1. Display part A, Ctrl-click several other parts, and invoke Remove Part, Reprocess, STL, and
   STEP from the ribbon. Repeat with a Shift range and Ctrl-drag. Confirm the action group remains
   highlighted until the command begins and A remains displayed unless it is removed.
2. Right-click inside a multi-part group and invoke each available action. Confirm the group is
   preserved. Right-click outside it and confirm only that deliberate gesture retargets and
   displays one part. Repeat with Menu and Shift+F10.
3. Import representative plate, I, U, and marking-heavy fixtures. Confirm normally presented
   parts are green even when technical parser/canonical/export disclosures are retained, and
   metadata or vendor trailer text does not create an orange flood.
4. Load a fixture with a genuinely omitted AK/IK/BO or rejected SI/KO/PU display feature. Confirm
   one concise orange issue per grouped feature kind, useful source context in **View Blockers**,
   and no approximation, perfection, or manufacturing-certification lecture in everyday UI.
5. Confirm visible text/contour markings remain on every surface mode and keep the row green.
   Export the same part and verify the disclosure still reports overlays as excluded rather than
   calling those markings solid-mesh operations.
6. Repeat the selection glyphs, tooltips, context menu, issue dialog, and command buttons at 8 pt
   and 18 pt, Compact and Comfortable, Light/Dark/High Contrast, and representative
   100%/150%/200% display scales.

No customer fixture content, generated export, screenshot, raw log, or build artifact is
committed by this record.
