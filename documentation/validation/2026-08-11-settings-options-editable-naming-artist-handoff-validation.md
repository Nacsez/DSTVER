# Settings Options, editable naming, and artist-handoff validation

Validation date: 2026-08-11

Reviewed workspace parent: `7fef7aa1917bc6859d688872eb27608bf068cdb7`

Implementation commit: `1feb6b423ae40e7921b2bfd8e232967c33d6fb9a`

Candidate branch: `agent/ui-polish-english-dstv-icons`

No installer, release tag, pull request, remote push, or publication artifact was created by
this pass. The testable local Release executable is
`bin/Release/net8.0-windows/DSTVER.exe`; raw validation logs and build artifacts remain ignored
by Git.

## Implemented contract

- Screenshot, STL, and shared STEP/STP naming fields are editable AntdUI dropdowns. Presets
  remain available, but custom literal prefixes, suffixes, and separators can be combined with
  the complete supported token set. Custom text wins over AntdUI's retained `SelectedValue` and
  survives INI save/load.
- Naming masks must contain at least one supported token and cannot exceed 180 characters or
  contain path separators, control characters, malformed braces, or unknown tokens. Invalid
  form values keep Settings open, focus the affected field, and explain how to correct it.
- Interaction and Workspace are consolidated into one scrollable **Options** tab. It contains
  reverse viewport zoom, optional DSTV line numbers, default-on viewport legend visibility,
  multi-part pre-rendering and its explanation, and the shortcut reminder.
- The compact-command, status-hint, and reset-layout controls are removed. Ribbon density now
  has one owner (Compact/Comfortable UI density and responsive overflow), the hidden Compact Bar
  command is retired, and footer hints cannot remain invisibly suppressed by a legacy key. Old
  scalar keys remain readable/preservable for configuration compatibility but have no current
  presentation effect.
- **Show legend in viewport** persists under the existing settings system and changes only the
  upper-left View/Mode/Overlay/Distance/Selection/State HUD card. Model geometry, contours,
  markings, orientation widget, and footer remain independent.
- Wheel input anywhere in Settings is routed through a lifecycle-managed message filter to the
  selected scrollable page. Every Select disables wheel mutation, separate dropdown popup HWNDs
  remain covered beyond the form boundary while Settings owns focus, and precision deltas are
  accumulated to normal 120-unit Windows wheel notches.
- Settings persistence uses an isolated `AppSettings` snapshot. Form values and normalization
  are saved from that candidate; the owner reloads the successful file afterward. A failed write
  or Cancel therefore cannot leak partial form values into the live workspace.
- `documentation/ICON_ARTIST_HANDOFF.md` supplies an artist-ready 33-file drop-in inventory:
  one eight-frame Windows ICO, 28 light/dark runtime command PNGs, and four review previews. It
  records exact paths, dimensions, RGBA/alpha/padding rules, current art aliases, accessibility,
  source-master and licensing delivery, manifest integration, and acceptance checks. There is
  no current wordmark, splash, About-page, installer-banner, or web-logo runtime slot.

## Review findings corrected before the final gate

The initial UI edit exposed three existing integration traps. Core naming normalization accepted
only exact presets; AntdUI 2.4.3 retained an old `SelectedValue` after editable text changed; and
successful-save normalization warnings could silently replace invalid text with a default. The
final implementation broadens core validation conservatively, reads editable `.Text`, preserves
custom values on load, and performs visible field validation before any settings mutation.

Independent runtime review then found that Settings mutated its shared `AppSettings` before the
file write succeeded, partial wheel deltas were amplified to whole notches, dropdown popup areas
outside the client rectangle escaped routing, and a retired compact-layout value was still
captured with a stale comment. The final code saves an isolated snapshot, accumulates signed
wheel remainder, routes active Settings popup input independently of popup bounds, stops
capturing the retired compact state, and documents the compatibility-only field accurately.

Documentation review removed the final Compact Bar command-table entry and old split-tab wording,
updated the manual matrix, qualified surrounding-whitespace normalization, and added an opacity
gate matching the artist preview requirement. Final independent reviews reported no blocker or
current Help/design contradiction.

## Automated evidence

SDK: .NET `8.0.422`

### Focused regression gates

The final integrated Settings, naming, persistence, legend, Help, documentation, responsive UI,
and brand-asset focus passed **199/199** Release tests. The final independent runtime re-review
passed **151/151** tests; the independent Help/documentation/asset re-review passed **87/87**.
These runs covered the real message-filter method, page-offset movement, popup HWND fallback,
precision-delta accumulation, filter disposal, stale AntdUI selection, custom INI round trips,
legend isolation, all 33 artist inventory paths/frames, preview opacity, and current-guidance
consistency.

### Final canonical Release gate

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass `
  -File .\tools\validation\Invoke-BuildSmoke.ps1 `
  -Configuration Release
```

Evidence directory:
`artifacts/validation/20260811-190537-634-p692-40bd05f9/`

The machine-readable summary records:

- the user-local .NET `8.0.422` SDK host;
- connected NuGet vulnerability auditing enabled;
- locked restore passed;
- warnings-as-errors Release build passed with zero warnings and errors;
- **829/829** tests passed;
- the application remained alive for five seconds; and
- intentional termination and process cleanup were verified.

Total duration: 171.0 seconds.

`summary.json` SHA-256:
`A4BB142FC2AC4993C4885AE6A05BE0636D3DABBCF3D625D64B1AFFBB5B11F562`.

## Manual checks for the maintainer pass

Automated coverage cannot replace final visual and physical-input review. Before accepting this
Settings pass:

1. At 8 pt and 18 pt, Compact and Comfortable, and representative 100%/150%/200% display scales,
   resize and snap Settings. Confirm Appearance, Paths, Export, and Options remain reachable and
   no former Interaction/Workspace or retired checkbox returns.
2. Choose a naming preset, edit it to `CompanyName_{FILENAME}_{DATE}`, save, restart, and confirm
   the exact custom convention returns and proposes the expected basename. Repeat with a header
   token such as `{PIECE}`. Try a path, unknown token, malformed brace, literal-only value, and
   overlength value; each must stay open with a field-specific correction message.
3. Wheel over page text, checkboxes, closed dropdowns, and an open dropdown extending beyond the
   form edge. Confirm only the page scrolls and no option changes. Repeat with a precision
   touchpad and confirm partial motion is not over-amplified.
4. Turn **Show legend in viewport** off and on, save/restart, and confirm only the upper-left HUD
   card changes. Recheck model, contour overlay, markings, orientation widget, and footer.
5. If practical, deny the settings destination write once and confirm the error leaves both the
   current workspace behavior and prior INI file unchanged.
6. Give `documentation/ICON_ARTIST_HANDOFF.md` to the prospective artist and confirm the stated
   file inventory, source/licensing package, and review matrix fit the engagement before artwork
   begins.

No customer fixture content, generated export, screenshot, raw log, or build artifact is
committed by this record.
