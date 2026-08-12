# Workspace Parts action selection and status validation

Validation date: 2026-08-11

Reviewed workspace parent: `f200d67b5f274ff1277ed9047371010777a1044b`

Implementation commit: `33c13ad7271e76eb516165ee7115fe8e15bdc88d`

Candidate branch: `agent/ui-polish-english-dstv-icons`

No installer, release tag, pull request, remote push, or publication artifact was created by
this pass. The testable local Release executable is
`bin/Release/net8.0-windows/DSTVER.exe`; raw validation logs and build artifacts remain ignored
by Git.

## Implemented contract

- Faces uses a measured small down-pointing caret instead of AntdUI's unreserved arrow. The
  affordance participates in caption measurement and remains clear in None, Small, and Large
  icon modes at supported font and density extremes.
- The left/right pane controls always retain their reviewed mirrored arrow artwork. None mode
  deliberately uses Small-mode arrow sizing instead of exposing ambiguous L/R captions.
- Workspace Parts rows show only the source filename plus one text-relative vector state glyph:
  grey outlined square for not processed, yellow circle for processing, green square for
  processed, and orange warning triangle for retained blocking evidence. No bracketed status is
  appended to the filename.
- Blocking parser, semantic, operation-accounting, geometry, canonical-solid, and processing
  evidence is retained per loaded part. Exactly one blocked target exposes **View Blockers**, a
  resizable, scrollable explanation containing stable code, stage, source location/context when
  available, consequence, and corrective next step.
- The displayed viewport/inspector part is independent from the ordered action group. A normal
  click or unmodified Up/Down changes the displayed part; Ctrl-click, Shift-click, and Ctrl-drag
  build an action group without changing it. Right-click preserves or predictably retargets the
  group, while the Menu key and Shift+F10 open the same actions without selection mutation.
- Remove Part, Reprocess, STL, and STEP use the action group from both ribbon and context menu.
  Group removal remains session-only, abandons the removed keys in the active pre-render ledger,
  and rejects late cancellation so the footer denominator/failure count cannot resurrect stale
  work.
- Single and grouped STL/STEP routes share one retained-payload eligibility path. Every candidate
  captures the exact immutable source snapshot, payload, path, and status, then revalidates
  workspace membership and identity immediately before writing. Shutdown cancellation reaches
  the export service, workspace mutation is disabled during a write, each destination remains
  atomic, and batch progress reaches 100 percent.
- Themed confirmation buttons and the blocker-dialog Close button derive minimum width and height
  from the active font, density, and DPI rather than fixed caption assumptions.
- Unexpected per-file reprocess exceptions are isolated, fully logged, and counted without
  escaping the async UI handler or publishing dialogs during shutdown.

The durable interaction and evidence decision is recorded in
[`ADR-0008`](../architecture/ADR-0008-workspace-parts-action-selection-and-status.md). The
selection-independent processing ownership and removal-ledger rule remain in
[`ADR-0004`](../architecture/ADR-0004-selection-independent-part-processing.md).

## Review findings corrected before the final gate

The first implementation exposed several state seams that ordinary happy-path UI checks would
not reveal. Operation-accounting records could be unaccounted or duplicated without carrying a
separate blocking diagnostic; the final status factory synthesizes stable source-linked blockers
for those fail-closed states. Group removal originally cancelled queue work without removing its
active progress-ledger revision, so intentional cancellation could be counted as a failure;
`AbandonKeys` now removes only those revisions while preserving unrelated progress.

The initial group-export route also paired retained geometry with the mutable current
`FileNode.SourceSnapshot` hash. A source refresh between selection and write could therefore
misstate provenance. The final route captures one exact immutable candidate, rejects active
reloads, uses its snapshot hash/path, shares the displayed-part document-status gate, and
revalidates exact snapshot and payload references before every write. Form closing now cancels
both single and group exports, and Remove/Clear/Reprocess cannot invalidate geometry during an
active export.

Keyboard review added Menu-key and Shift+F10 access to the Workspace Parts context menu. A final
async review also contained unexpected reprocess exceptions per file and suppressed shutdown UI.

## Automated evidence

SDK: .NET `8.0.422`

### Focused regression gate

The integrated Workspace Parts, command-bar, modal, status/blocker, selection, ledger,
provenance/cancellation, Help, and documentation filter passed **166/166** Release tests. A
separate export/selection focus passed **22/22**. The pre-canonical isolated full assembly passed
without failures; the canonical rebuilt assembly below is the authoritative final count.

### Final canonical Release gate

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass `
  -File .\tools\validation\Invoke-BuildSmoke.ps1 `
  -Configuration Release
```

Evidence directory:
`artifacts/validation/20260811-205336-020-p52396-22fc58ce/`

The machine-readable summary records:

- the user-local .NET `8.0.422` SDK host;
- connected NuGet vulnerability auditing enabled;
- locked restore passed;
- warnings-as-errors Release build passed with zero warnings and errors;
- **888/888** tests passed;
- the application remained alive for five seconds; and
- intentional termination and descendant cleanup were verified.

Total duration: 170.69 seconds.

`summary.json` SHA-256:
`20C94B2C48264BE4F4C47D77FB16BEC7E0AB8E32DF641D5F958FF0D62C0D4574`.

## Manual checks for the maintainer pass

Automated coverage cannot replace final pointer, native-menu, monitor, and visual review. Before
accepting this UX pass:

1. At 8 pt and 18 pt, Compact and Comfortable, Light/Dark/High Contrast, and representative
   100%/150%/200% display scales, inspect Faces in None/Small/Large. Confirm the down caret never
   overlaps its caption and both pane arrows remain centered and directional in every mode.
2. Load parts that exercise all four row states. Confirm filename width is no longer consumed by
   labels, every glyph is crisp and distinguishable by shape, hover text is accurate, and the
   warning triangle replaces rather than accompanies the normal lifecycle glyph.
3. Keep part A displayed while using Ctrl-click, Shift-click, and Ctrl-drag to target other rows.
   Scroll the pane, right-click inside/outside the group, and use both Menu and Shift+F10. Confirm
   only a normal unmodified selection changes the viewport and inspector.
4. Exercise Remove Part and Reprocess from ribbon and context menu on one and several targets.
   During active pre-rendering, remove one target and then every remaining target; confirm the
   footer total/failure count updates immediately and never returns after late cancellation.
5. Open a real **View Blockers** result and the Clear All/export confirmations at font/DPI
   extremes. Confirm text wraps or scrolls, every button caption is fully visible, and View
   Blockers is absent for unblocked rows and multi-part groups.
6. Batch STL and STEP with two eligible parts and one blocked or unprocessed part. Confirm one
   folder is requested, selection never moves, eligible files receive non-colliding beta
   suffixes, progress reaches completion, and the summary separates skipped, blocked, failed,
   and cancelled work. Repeat after deliberately refreshing one candidate before its write and
   confirm stale provenance is skipped rather than exported.

No customer fixture content, generated export, screenshot, raw log, or build artifact is
committed by this record.
