# Modern CAD UI manual validation checklist

Last updated: 2026-08-11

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
- the compact checked pane-arrow utilities sit immediately before Help, have complete
  accessible names/tooltips, and hide/restore Workspace Parts and the inspector without changing
  selection, processing, or camera state. At 8–18 pt and 100/150/200% DPI, centered mirrored
  arrows remain visible in None/Small/Large; None uses the Small text-relative arrow size and
  never falls back to L/R captions. The arrows remain present through hover, checked, and
  disabled states;
- drag each splitter, hide and restore its panel, and confirm the previous width returns. Close
  while either or both panels are hidden, reopen, restore them, and confirm safe clamped widths;
  confirm hidden panes leave no residual edge rail and the arrows remain their reveal controls;
- the inspector contains Header Info and DSTV only. Screenshot, STL, and STEP remain available
  from the command bar, and no redundant inspector Export tab remains;
- the DSTV tab contains only the responsive source-line table. Its optional line-number column
  still follows Settings; no Search/filter header or Line Information detail surface remains;
- right-click editable AntdUI text fields that remain in Settings, Parts List, and Command Search.
  Undo, Redo, Cut, Copy, Paste, Delete, and Select All must be presented in English;
- Header, DSTV, Settings, Parts List, Command Search, Help, modal, alert/banner, and
  status/progress surfaces use the same effective theme and do not clip or overlap; long text
  wraps or remains reachable by scrolling rather than being cut off. Trigger Clear All, a long
  export confirmation, and View Blockers; every footer button must contain its full caption at
  8 pt/18 pt, Compact/Comfortable, and 100/150/200% DPI. Exercise normal, hover, pressed,
  toggled, disabled, then re-enabled states in Light and Dark; captions must retain readable
  contrast throughout. Open every popup/modal route with a neutral or Cancel action and hover
  each button; Light-theme Cancel text must not fade into its hover background;
- Parts List multi-selection, double-click import, sorting, filters, column visibility,
  resize/reorder, and persisted layout behave as before. During a left-button range drag,
  scroll down and back up with the wheel or touchpad while holding the pointer still; the
  highlighted endpoint must stay under the pointer and mouse-up must preserve the full range;
- open Parts List and confirm its native title bar shows the DSTVER logo and standard minimize,
  maximize, resize, and taskbar behaviors. Import with the button and by double-click; the same
  Parts List stays open and the imported part is immediately usable in MainForm. Invoke
  **Parts List** again while its window is behind another window, then while minimized: the same
  instance comes forward in the first case and restores maximized in the second, with no duplicate;
- while Parts List is open, open Settings. Confirm Settings retains modal priority and both
  MainForm and Parts List reject interaction until Save or Cancel closes it. Repeat after a failed
  settings write, then confirm Parts List is re-enabled and no live setting was partially applied;
- use right-aligned alias controls ordered **Use Alias**, dropdown, **+**, and **-**. Add a uniquely
  named existing folder with **+**, select it in the dropdown, and confirm that selection alone
  does not reload while the checkbox is off. Check **Use Alias** and confirm the table refreshes
  and imports from that folder without changing the default Parts Path; uncheck it and confirm the
  default folder reloads. Confirm the alias persists after restart. Cancel the prompt, try a blank
  or duplicate name and a missing folder, and simulate a failed atomic write; none may add or
  partially expose an alias;
- select an alias and choose **-**. Answer **No** and confirm nothing changes; repeat with **Yes**
  and confirm only the saved shortcut is removed, never its folder or source files. Repeat for the
  active alias and after a failed atomic write, preserving the effective folder and live catalog
  whenever deletion cannot commit;
- open and refresh a large or deliberately slowed folder, then switch aliases in both directions.
  Confirm the Parts List loading bar appears while the table is populated, disappears on completion or error,
  and never permits a stale scan to replace the latest requested folder;
- at 8-18 pt, Compact/Comfortable density, 100/150/200% DPI, and light/dark/High Contrast themes,
  confirm Clear Filters remains on the command side while **Use Alias**, the dropdown, **+**, and
  **-** remain right aligned in that order, readable, keyboard accessible, and horizontally
  reachable without clipping the table or path controls;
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
- viewport pan, reset, geometry colors, and geometry output are unchanged. At 100/150/200% DPI,
  short and continuous orbit/zoom gestures move smoothly, reach the exact requested final camera
  state, and stop without inertia or drift. Render Mode changes only the surface material,
  Overlays changes only theme-aware contour highlights, and geometry/text markings remain visible
  in every combination; every ribbon button's complete icon/text block stays vertically centered
  and the HUD grows or wraps to keep long selections readable;
- Faces shows a small measured downward caret in None, Small, and Large modes; it never overlaps
  the caption or uses the former right-pointing arrow at any supported font/density/DPI;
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
  lifecycle state, and orbit, resize, render-mode, and part-selection input remain responsive.
  Narrow the window until lifecycle and progress stack, use a long filename without spaces, and
  confirm the full stage plus `Working` or the integer percentage remains visible before widening
  back to the compact arrangement;
- each tree node independently advances through `PROCESSING` to `PROCESSED` or
  `PROCESSING ERROR`; a non-selected failure does not change the selected document;
- selecting a queued part promptly displays its nominal preview, while selecting a completed
  part displays its retained detailed model without a `PROCESSED -> PROCESSING -> PROCESSED`
  label or footer flicker;
- selecting every completed part twice performs only one detailed CPU build for each immutable
  source/options identity;
- rapid A/B/C navigation cannot publish an old result into the current viewport and does not
  cancel useful background work for another loaded part;
- **Reprocess** replaces only the Workspace Parts action group's retained identities/results,
  while Remove Part and Clear All cancel and release only the corresponding retained work;
- during an active multi-part pre-render, remove one queued/processing part. The footer total
  immediately excludes it, unrelated parts continue, and its late cancellation never increments
  the failure count. Then remove every remaining tracked part through group **Remove Part** and
  confirm progress hides without a delayed failure summary or footer resurrection.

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

## Workspace Parts status, group selection, and batch actions

Load at least six parts including one not processed, one processing, two processed, one that
fails without usable display geometry, and one with a source feature known not to appear in the
final displayed presentation. Include successful preview-applied/canonical processing evidence
and an export/certification gate diagnostic on otherwise usable processed parts. Verify:

- with an empty workspace, **Group By**, **Sort By**, and **Ascending/Descending** remain visible
  and usable. At 8-18 pt, Compact/Comfortable density, 100/150/200% DPI, light/dark/High Contrast,
  and the narrowest supported pane, their scalable icons remain clear and the controls move to a
  second header row rather than clipping;
- a new or invalid workspace layout shows a flat list sorted by Filename descending. Restart
  after choosing each sort field, both directions, and each group field; the normalized choices
  restore. Older layouts with no new keys use the same defaults;
- **Group By** offers None, Order Identification, Drawing Identification, Phase Identification,
  Piece Identification, Steel Quality, Profile, and Code Profile, with only one checked property.
  Each choice creates collapsed `Property: Value` headers, including `(Not specified)` for blank
  metadata; expand and collapse groups independently. The red clear X, None, and choosing the
  checked property again all restore the flat list without changing its sort;
- **Sort By** offers Filename, every grouping field, Quantity Of Pieces, Length, Weight By Meter,
  and Painting Surface By Meter. Confirm case-insensitive alphabetic ordering for text, numeric
  ordering for quantity and measurement fields, deterministic ties, and correct reversal by the
  direction toggle in both flat and grouped lists;
- group headers stay ascending by default while direction reverses parts inside them. Enable the
  default-off Settings > Options checkbox **Sort Group By Fields**, save, and confirm direction
  also reverses the headers immediately and after restart. Cancel and a failed settings write
  leave both the preference and current ordering unchanged;
- change sort/direction, import, and reprocess while groups are expanded and confirm surviving
  groups keep their expansion. Changing the grouping property creates newly collapsed groups;
- rows contain filenames without appended bracketed state labels; the grey outlined square,
  yellow circle, green square, and orange warning triangle remain crisp and distinguishable in
  every theme, including High Contrast. Orange appears only for the no-usable-geometry failure or
  the source feature absent from final presentation. Successful preview-applied/canonical
  processing evidence and export/certification gate diagnostics leave otherwise usable parts
  green. Hover and screen-reader text name the same state;
- load a part with visible SI/KO/PU markings and confirm it remains green when those markings are
  present. Inspect its export disclosure and confirm the overlays are still reported as excluded,
  not as solid-mesh operations;
- right-click an orange row and open **View Blockers**. Confirm the resizable dialog identifies
  the file, stable code, stage, source line/context when available, effect, and next step, and
  that Close never clips. View Blockers is absent for normal processed rows and action groups;
- click A normally and note the viewport/inspector. Ctrl-click C and E, Shift-click a range, and
  Ctrl-drag across several rows, first flat and then across expanded property groups. The action
  group changes, but A remains displayed until a normal unmodified part-row click selects another
  single row. Property headers never become display selections or command targets;
- use Up/Down and Shift-click with collapsed and expanded groups. Navigation and ranges follow
  visible expanded part rows only. Collapse a group containing existing action targets and
  confirm those targets remain selected and available to commands when the group is reopened;
- right-click inside the group and confirm it remains intact. Right-click outside it and confirm
  that one row becomes both the action target and displayed part;
- focus Workspace Parts and open the same menu with both the keyboard Menu key and Shift+F10;
  confirm neither gesture changes the displayed part or action group;
- invoke Remove Part and Reprocess from both ribbon and context menu. Every action target is
  handled once, unrelated rows remain loaded, source files remain unchanged, and background work
  never drives selection;
- select two processed/exportable parts plus one blocked or unprocessed part, then run STL and
  STEP. One folder is requested, the displayed part never changes, eligible outputs receive
  non-colliding mandatory beta suffixes, existing files remain untouched, and the warning summary
  accurately separates completed, skipped, preflight-blocked, and failed items.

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
| Translucent Blue | blue surface and both marking layers | blue surface, markings, theme-aware contours |
| Light Grey | surface and both marking layers | surface, markings, theme-aware contours |
| Colored Faces | surface and both marking layers | surface, markings, theme-aware contours |
| Metal Material | surface and both marking layers | surface, markings, theme-aware contours |

Confirm the contour palette separately from the surface palette:

| Application theme | Visible physical contour | Hidden/X-ray contour |
| --- | --- | --- |
| Light | high-contrast bright pink | muted green, visually subordinate |
| Dark | bright yellow | muted blue, visually subordinate |

In both themes, Translucent Blue must remain blue; changing the hidden-contour palette must not
recolor its triangles. On a long I, U, angle, or hollow-section fixture, establish front and rear
contours, then zoom from fitted view to the nearest allowed view and back. Unbiased strict depth
classification and projected-AABB clip planes must keep every rear contour in the hidden style at
every zoom value. Repeat while orbiting and confirm no line changes to the visible style until its
geometry actually becomes unoccluded from the camera.

With Overlays both on and off, inspect a through hole, a countersink, a bevel, and an applied cut
in every surface mode. Walls and prepared faces whose normals differ from adjacent stock must
separate visibly through lightweight normal-based shading; Colored Faces and Translucent Blue
must not flatten those surfaces, and changing the contour palette must not change surface
shading. Judge a coplanar recess floor by its physical depth and boundary rather than expecting a
semantic inner-face tint.

For every presentation transition, confirm the selected part, camera, processing state, and cached
result remain unchanged. Exercise `Ctrl+1` through `Ctrl+4`, `Ctrl+M`, `Ctrl+H`, the visible ribbon
buttons, and overflow copies; checked state and live tooltips must agree. Exercise short and
continuous left-drag orbit plus wheel zoom at 100/150/200% DPI; motion must be continuous, settle
promptly at the exact accumulated input, and never coast or drift after release.

Process these local physical-through-hole fixtures:

- `0008-SE0008__DNA__I_S12X31-8__L943p7.nc1` (six front-face holes and twelve entry/exit
  contour rings);
- `0008-SE0004__DNA__U_MCP-200__L322p25.nc1` (two front-face holes and four entry/exit
  contour rings);
- `Frame_34__DNA__L_L50-50-7-8__L4301p89.nc1` (four front/vertical-leg holes and eight
  entry/exit contour rings); and
- `DSTV_Angle__DNA__L_L38-1-38-1-3-18__L304p8.nc1` (every eligible Front/vertical-leg hole
  has one physical opening and two rings).

With **Overlays** enabled, orbit each part from visible and hidden-face angles and confirm both
rings stay bounded to the correct local material wall for every hole. Then disable **Overlays**
and inspect all four surface modes. Every listed hole must remain visibly open through the solid;
turning contours off must not reveal an uncut web/wall/angle leg, change the mesh, restart
processing, or move the text marking. Operation evidence must record each `BO` as preview-applied. If an
unrelated operation is blocked, diagnostics may include
`VALIDATED-SOLID-PREVIEW-PARTIAL`, but must not include the global
`VALIDATED-SOLID-PREVIEW-BLOCKED` after a printable recovery succeeds. An overlay ring by itself
does not pass this check. Repeat the same solid-axis and two-ring contract on a generated or
available `L` fixture with an eligible Bottom/horizontal-leg through hole; Front and Bottom angle
recovery must remain within their paired material-wall domains.

Separately orbit the remaining fallback and internal-feature fixtures with **Overlays** enabled
and disabled:

- `DSTV_Channel__DNA__U_PFC76-2-38-1-6-35__L304p8.nc1` (blocked source operations produce no
  physical `BO` rings or unapplied contour paths); and
- `DSTV_Beam__DNA__I_UC152-4-152-4-6-35__L304p8.nc1` (the successfully integrated front-face
  internal cut contributes its rectangular boundary from final solid topology).

Confirm the nominal fallback boundary remains coherent and no unapplied `BO` ring or
`AK`/`IK`/`SC` source path appears as a diagonal, bowtie, duplicated perimeter, or false opening.
For the I-section, confirm the internal opening remains in the solid with Overlays off and its
complete bounded contour appears when Overlays is on. For every fixture, the normal overlay must
agree with displayed-solid topology in both directions: no ring/path without a physical feature,
and no successfully applied internal boundary missing from the overlay.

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
