# Inspector, localization, Settings, and panel-icon validation

Validation date: 2026-08-11

Reviewed workspace parent: `7ed5d0eea257aebf0cc94e69d8adf18cdc40d9bc`

Implementation commit: `327e735dd7840744efa881f67d229ba45de87ca9`

Candidate branch: `agent/ui-polish-english-dstv-icons`

No installer, release tag, pull request, remote branch, or publication artifact was created by
this pass. The testable local Release executable is
`bin/Release/net8.0-windows/DSTVER.exe`; raw validation logs remain ignored by Git.

## Implemented fit-and-finish contract

- An application-owned English `AntdUI.ILocalization` provider is installed before theme or
  form creation. It supplies English Undo, Redo, Cut, Copy, Paste, Delete, and Select All labels
  for AntdUI text-field context menus, plus the library-level date, filter, table, loading, and
  empty-state vocabulary used by current controls.
- The DSTV inspector now consists only of the source-ordered, full-height line table. The
  redundant Search/filter header, line counter, and Line Information surface were removed while
  optional line numbers, selection callbacks, virtualization, scrolling, and responsive theming
  remain intact.
- The session-only command is consistently labeled **Remove Part** in Workspace Parts, the
  viewport, Help, current design guidance, and regression tests. It does not modify or delete an
  NC1 source file.
- Settings opens with a `1290 x 1020` logical client area, exactly 150% of the former
  `860 x 680` dimensions. It retains its sizable native frame, responsive/scrollable pages, and
  pre-paint working-area clamp for smaller displays.
- The L/R pane utilities use reviewed mirrored panel-arrow PNGs in Small and Large icon modes.
  None preserves the compact L/R fallback. Normal, hover, checked, and checked-hover states keep
  the same image, while full accessible names, dynamic tooltips, and Command Search labels remain
  available.
- The four new 64-pixel light/dark PNGs are pinned in the asset manifest. Their repeatable
  project-owned source is `tools/assets/Build-PanelToggleIcons.ps1` and their provenance/change
  procedure is recorded in `documentation/ASSET_PROVENANCE.md`.

## Review findings corrected before the final gate

The first localization implementation set only the `en-US` process UI culture. Independent
review against the locked AntdUI 2.4.3 behavior found that its built-in Input menu labels resolve
through `Localization.Provider`; culture alone can therefore leave the Chinese fallback strings
visible. The final implementation installs a provider and tests all seven edit-menu keys. A
second independent review confirmed the provider lifetime, startup order, exact key set, and
unknown-key fallback, with no remaining blocker.

A documentation audit also found and corrected the last current Help summary that described the
removed DSTV search/detail workflow. Dated historical validation and audit records were left
unchanged because they remain evidence of their original states, not current instructions.

## Automated evidence

SDK: .NET `8.0.422`

### Focused regression gate

The final DSTV inspector, English localization, command bar, panel-arrow assets, panel state,
responsive Settings, Project Explorer, Help, and contributor-guidance filter passed
**158/158** tests in Release. The independent localization re-review separately passed its
10-test focus and found no code, lifecycle, or documentation blocker.

### Final canonical Release gate

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass `
  -File .\tools\validation\Invoke-BuildSmoke.ps1 `
  -Configuration Release
```

Evidence directory:
`artifacts/validation/20260811-180635-419-p46728-f9b6610b/`

The machine-readable summary records:

- connected NuGet vulnerability auditing enabled;
- locked restore passed;
- warnings-as-errors Release build passed with zero warnings and errors;
- **801/801** tests passed;
- the application remained alive for five seconds; and
- intentional termination and descendant cleanup were verified.

Total duration: 166.9 seconds.

`summary.json` SHA-256:
`0B0B471C1E0786C5F3505946A52BA9DB16CBBB021970CD4C8C49F392821182E7`.

## Manual checks for the maintainer pass

Automated tests do not claim native popup positioning, final visual centering, or monitor-specific
window behavior. Before visual acceptance:

1. Right-click editable fields in Settings, Parts List, and Command Search. Confirm every enabled
   and disabled menu item is English in Light, Dark, and System themes.
2. Open a long file's DSTV tab. Confirm the line table uses the full tab, retains source order,
   scrolls smoothly, and shows/hides line numbers from Settings without a Search or Line
   Information section returning.
3. Exercise L and R in None, Small, and Large modes at 8 and 18 pt plus Compact and Comfortable
   density. Confirm arrows remain centered and present through hover/checked states, L/R appear
   only in None mode, and pane hide/restore behavior is unchanged.
4. Open Settings on the normal test display and on a smaller or highly scaled display. Confirm
   the roomier default is apparent where space permits, the window starts inside the working
   area, and every control remains reachable by resizing or scrolling.
5. Right-click Workspace Parts and the viewport. Confirm both say **Remove Part**, remove only the
   loaded session entry, and leave the source NC1 file on disk.

No customer fixture content or raw validation log is committed by this record.
