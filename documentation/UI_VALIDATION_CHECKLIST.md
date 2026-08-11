# Modern CAD UI manual validation checklist

Last updated: 2026-08-10

Record the commit, Windows build, display scale, effective theme, selected preference, UI
density, font size, window state, and screenshot path for each run. A blank result is not a
pass. Do not treat this checklist as completed until evidence has been captured from the built
application.

## Required matrix

Run all application-owned windows in System, Light, Dark, and Windows High Contrast. For the
System preference, change the Windows app theme while DSTVER is open and confirm every open
form updates. Exercise 100%, 150%, and 200% scaling; Comfortable and Compact density; and every
supported integer font size from 8 through 18 pt. Include the transition **18 pt Comfortable ->
8 pt Compact -> 18 pt Comfortable** without restarting, which detects stale minimum-size state.
At minimum, default, and maximized states supported by each surface verify:

- primary commands never clip; secondary commands enter **More** in a stable order;
- None removes command images without hiding actions; Small images target two-thirds of
  adjacent text height; Large images target one-and-a-half times
  text height; both light/dark PNG sets remain crisp at each tested DPI;
- keyboard focus is visible, Tab order is usable, Ctrl+K opens command search, Enter executes,
  and Escape closes dialogs and the command search;
- there are no white client borders, tab frames, dropdown arrows, progress tracks, menus,
  scrollbars, or focus rectangles in Dark mode;
- splitters remain draggable and saved pane widths, collapsed panes, and inspector tab restore;
  save at 100%, reopen at 150% and 200%, and confirm pane proportions remain usable rather
  than replaying the old device-pixel width;
- Workspace Parts uses the full left-pane height, its empty state remains readable, and file
  drag/drop still works. Confirm no timestamp-only Import Queue surface remains;
- the compact checked **L** and **R** utilities sit immediately before Help, have complete
  accessible names/tooltips, and hide/restore Workspace Parts and the inspector without changing
  selection, processing, or camera state. At 8–18 pt and 100/150/200% DPI, None retains the L/R
  caption fallback while Small/Large show centered mirrored panel arrows at their documented
  text-relative size; the arrows remain present through hover, checked, and disabled states;
- drag each splitter, hide and restore its panel, and confirm the previous width returns. Close
  while either or both panels are hidden, reopen, restore them, and confirm safe clamped widths;
  confirm hidden panes leave no residual edge rail and L/R remain their persistent reveal controls;
- the inspector contains Header Info and DSTV only. Screenshot, STL, and STEP remain available
  from the command bar, and no redundant inspector Export tab remains;
- the DSTV tab contains only the responsive source-line table. Its optional line-number column
  still follows Settings; no Search/filter header or Line Information detail surface remains;
- right-click editable AntdUI text fields that remain in Settings, Parts List, and Command Search.
  Undo, Redo, Cut, Copy, Paste, Delete, and Select All must be presented in English;
- Header, DSTV, Settings, Parts List, Command Search, Help, modal, alert/banner, and
  status/progress surfaces use the same effective theme and do not clip or overlap; long text
  wraps or remains reachable by scrolling rather than being cut off;
- Parts List multi-selection, double-click import, sorting, filters, column visibility,
  resize/reorder, and persisted layout behave as before. During a left-button range drag,
  scroll down and back up with the wheel or touchpad while holding the pointer still; the
  highlighted endpoint must stay under the pointer and mouse-up must preserve the full range;
- Settings keeps its sizable native frame and normal resize grip. Exercise edge/corner resizing
  and Windows snap, then constrain the window and confirm every Appearance, Paths, Export, and
  Options control remains reachable by scrolling. Wheel over the tab background, a checkbox,
  each editable naming field, and each finite selector; only the current page may scroll and no
  hovered selector value may change. Open a dropdown near the lower form edge and repeat over
  the portion extending outside the client area; precision touchpad input must accumulate
  smoothly rather than jumping one full notch per partial packet. Preview updates immediately,
  Cancel leaves the owner unchanged, and Save applies all choices. Simulate a failed settings
  write and confirm it leaves the live workspace and previous settings file unchanged;
- Theme, black, white, light/dark gray, and light/dark blue viewport backgrounds preview and
  apply independently of the readable System/Light/Dark application chrome;
- the information glyph before the **Pre-render all imported parts** explanation remains visible,
  and its tooltip and accessible description explain sequential background work, faster later
  selection, longer imports, and session-cache use;
- Options contains reverse viewport zoom, optional DSTV line numbers, pre-rendering, and
  **Show legend in viewport** only. The former compact-command, status-hint, and reset-layout
  controls remain absent. Turn the legend off/on and confirm only the upper-left viewport card
  changes; geometry, contour overlays, markings, orientation widget, and footer remain visible;
- viewport orbit, pan, zoom, reset, geometry colors, and geometry output are unchanged. Render
  Mode changes only the surface material, Overlays changes only yellow/blue contour highlights,
  and geometry/text markings remain visible in every combination; every ribbon button's complete
  icon/text block stays vertically centered and the HUD grows or wraps to keep long selections
  readable;
- Classic remains the default clickable orientation cube. Directional Arrows displays
  +X/-X/+Y/-Y/+Z/-Z as an opt-in aid, has no invisible cube hit target, and does not follow
  Render Mode. Exercise size levels 1 through 5; level 3 must match the former widget size and
  all levels must fit cleanly. The optional nearest-face setting remains independent and off by
  default, and its complete value occupies an unclipped dedicated HUD line;
- native open/save/folder dialogs remain Windows-owned and the main window frame still snaps,
  minimizes, maximizes, and resizes normally.

Also seed the legacy main-window settings with `3136 x 2254` at a position having only an
80-pixel intersection with a `1920 x 1080` monitor. The restored normal window must fit wholly
inside the selected monitor's working area. Narrow the inspector, exercise Header Info and DSTV,
trigger a long unavailable reason, and verify each caption, icon, and wrapped reason remains
reachable without ellipsis or cropping.

## State and accessibility coverage

Capture empty, not-processed, processing, processed, and processing-error states, plus enabled,
disabled, hovered, focused, and selected controls. Confirm every lifecycle state
has a symbol and text as well as color. Check text at WCAG AA contrast, interactive boundaries
at 3:1, selection text readability, error/warning/success distinction, and complete keyboard
operation. In High Contrast, confirm DSTVER uses Windows system colors rather than its custom
accent palette.

Acceptance requires zero clipping or overlap, visible keyboard focus, no color-only status,
no unexpected workflow changes, and no light client chrome in Dark mode.

## Multi-part background-processing coverage

Import at least 12 distinct synthetic or redistribution-approved parts with **Pre-render all
imported parts** enabled, including one intentionally slow detailed build and one processing
failure. Verify:

- the batch never changes the user's tree selection after the initial import selection;
- the footer continuously reports completed/total progress without obscuring its message or
  lifecycle state, and orbit, resize, render-mode, and part-selection input remain responsive;
- each tree node independently advances through `PROCESSING` to `PROCESSED` or
  `PROCESSING ERROR`; a non-selected failure does not change the selected document;
- selecting a queued part promptly displays its nominal preview, while selecting a completed
  part displays its retained detailed model without a `PROCESSED -> PROCESSING -> PROCESSED`
  label or footer flicker;
- selecting every completed part twice performs only one detailed CPU build for each immutable
  source/options identity;
- rapid A/B/C navigation cannot publish an old result into the current viewport and does not
  cancel useful background work for another loaded part;
- **Reprocess** replaces only the selected part's retained identity/result, while Remove Part
  and Clear All cancel and release the corresponding retained work.

## Session removal and viewport context coverage

Load at least three parts, including one with retained processing, and verify:

- **Clear All** opens a themed confirmation before any state changes. Cancel preserves
  Workspace Parts, the selected part, viewport, and retained work;
- confirming **Clear all** immediately paints an empty Workspace Parts list, clears selected
  viewport data, and releases the owned work without deleting or modifying any NC1
  source file;
- removing the final part through either Workspace Parts or the viewport immediately paints the
  list empty without requiring a resize;
- a right-button drag continues to pan and does not open the context menu on release;
- a stationary right-click opens a themed menu whose enabled **Remove Part** action is
  session-only, whose **Faces** submenu is ordered Top, Bottom, Left, Right, Front, Back, and
  whose **Reset View** action matches `Ctrl+R`;
- each face command changes only orientation while preserving target and zoom; **Reset View**
  restores the fitted home camera.

## Export preference coverage

For each theme and at representative 8 pt/18 pt and 100%/200% combinations, open Settings >
Export, resize and snap the window, and verify all controls and the token explanation remain
reachable by scrolling at the minimum practical size. Save, restart, and confirm persistence for:

- PNG, JPEG, and BMP as the default screenshot type;
- every screenshot, STL, and shared STEP/STP naming preset using `{FILENAME}`, `{DATE}`, `{TIME}`,
  and representative NC1 header fields, plus custom masks such as
  `CompanyName_{FILENAME}_{DATE}` and `{PIECE}_REV-A`.

Confirm the file-type control opens as a finite dropdown, while all three naming controls offer
presets and accept keyboard-edited prefix/suffix text. After selecting a preset, edit it, save,
restart, and verify the exact custom mask survives rather than the old selected preset. Invalid
empty, literal-only, over-180-character, path, malformed-brace, and unknown-token values must
keep Settings open with field-specific guidance. Capture screenshots in all three formats and
verify the saved pixel dimensions match the current viewport. Confirm `{DATE}` and `{TIME}` use
`yyyyMMdd` and `HHmmss`, all populated NC1 header tokens expand from the selected part, blank
header values become `NA`, generated names remain basenames, and model masks cannot remove the
`validated-beta` STL or `faceted-beta` STEP suffix and extension.

## Render-mode, contour, marking, and Help regression spot checks

On a fully processed fixture containing physical holes, a geometry marking, and asymmetric text,
exercise the complete presentation matrix:

| Surface mode | Overlays off | Overlays on |
| --- | --- | --- |
| Translucent Blue | surface and both marking layers | surface, markings, yellow visible contours, blue hidden contours |
| Light Grey | surface and both marking layers | surface, markings, yellow visible contours, blue hidden contours |
| Colored Faces | surface and both marking layers | surface, markings, yellow visible contours, blue hidden contours |
| Metal Material | surface and both marking layers | surface, markings, yellow visible contours, blue hidden contours |

For every transition, confirm the selected part, camera, processing state, and cached result remain
unchanged. Exercise `Ctrl+1` through `Ctrl+4`, `Ctrl+M`, `Ctrl+H`, the visible ribbon buttons,
and overflow copies; checked state and live tooltips must agree.

Process these local physical-through-hole fixtures:

- `0008-SE0008__DNA__I_S12X31-8__L943p7.nc1` (six front-face holes and twelve entry/exit
  contour rings); and
- `0008-SE0004__DNA__U_MCP-200__L322p25.nc1` (two front-face holes and four entry/exit
  contour rings).

With **Overlays** enabled, orbit each part from visible and hidden-face angles and confirm both
rings stay bounded to the correct local material wall for every hole. Then disable **Overlays**
and inspect all four surface modes. Every listed hole must remain visibly open through the solid;
turning contours off must not reveal an uncut web/wall, change the mesh, restart processing, or
move the text marking. Operation evidence must record each `BO` as preview-applied. If an
unrelated operation is blocked, diagnostics may include
`VALIDATED-SOLID-PREVIEW-PARTIAL`, but must not include the global
`VALIDATED-SOLID-PREVIEW-BLOCKED` after a printable recovery succeeds. An overlay ring by itself
does not pass this check.

Separately orbit the remaining fallback-sanitization fixtures with **Overlays** enabled and
disabled:

- `Frame_34__DNA__L_L50-50-7-8__L4301p89.nc1` (eight bounded source-intent `BO` rings); and
- `DSTV_Channel__DNA__U_PFC76-2-38-1-6-35__L304p8.nc1` (no `BO` rings).

Confirm the nominal fallback boundary remains coherent and no unapplied `AK`/`IK`/`SC` source
path appears as a diagonal, bowtie, or duplicated perimeter. The Frame 34 rings remain
unapplied source intent under the current capability boundary: they must disappear when
**Overlays** is disabled and must not be reported as physical holes or applied operations.

Read an asymmetric SI/Sn marking from the outward material side on Front, Behind, Top, and
Bottom where fixtures are available. The characters must read forward and upright without
moving to another face or shifting their bounding footprint.

Open Help with F1 at minimum and default window sizes, then repeat at 8 pt and 18 pt. Confirm:

- the grouped article tree remains fixed/readable and the current article is identified;
- a keyboard user can reach the skip link, navigation, search, article, and related topics with
  visible focus, and each page has one clear main landmark and ordered heading hierarchy;
- article sections use readable whitespace/separators rather than capsule dashboards, body lines
  remain comfortable to scan, and tables remain reachable without clipping;
- beginner tasks explain purpose, prerequisites, visible labels, numbered steps, expected result,
  and likely recovery without assuming prior DSTV/CAD knowledge; and
- searches such as `open nc1`, `rotate model`, `delete part`, `clear all confirmation`,
  `jump to face`, `orientation widget size`, `icons too big`, `processing slow`,
  `screenshot file type`, `header naming mask`, `cannot export`, and `text backwards` return useful
  local articles without launching a browser or requiring a network connection.
