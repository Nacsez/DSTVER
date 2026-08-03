# Modern CAD UI manual validation checklist

Last updated: 2026-08-03

Record the commit, Windows build, display scale, effective theme, selected preference, UI
density, font size, window state, and screenshot path for each run. A blank result is not a
pass. Do not treat this checklist as completed until evidence has been captured from the built
application.

## Required matrix

Run all application-owned windows in System, Light, Dark, and Windows High Contrast. For the
System preference, change the Windows app theme while DSTVER is open and confirm every open
form updates. Exercise 100%, 150%, and 200% scaling; Comfortable and Compact density; and 8,
10, 14, and 18 pt fonts. At minimum, default, and maximized window sizes verify:

- primary commands never clip; secondary commands enter **More** in a stable order;
- None removes command images without hiding actions; Small images target two-thirds of
  adjacent text height; Large images target one-and-a-half times
  text height; both light/dark PNG sets remain crisp at each tested DPI;
- keyboard focus is visible, Tab order is usable, Ctrl+K opens command search, Enter executes,
  and Escape closes dialogs and the command search;
- there are no white client borders, tab frames, dropdown arrows, progress tracks, menus,
  scrollbars, or focus rectangles in Dark mode;
- splitters remain draggable and saved pane widths, collapsed panes, and inspector tab restore;
- project explorer and import queue empty states remain readable and file drag/drop still works;
- Header, DSTV, Export, Settings, Parts List, Command Search, Help, modal, and message surfaces
  use the same effective theme and do not clip or overlap;
- Parts List multi-selection, double-click import, sorting, filters, column visibility,
  resize/reorder, and persisted layout behave as before;
- Settings preview updates immediately, Cancel leaves the owner unchanged, and Save applies all
  appearance, path, interaction, and workspace choices;
- Theme, black, white, light/dark gray, and light/dark blue viewport backgrounds preview and
  apply independently of the readable System/Light/Dark application chrome;
- the **Pre-render all imported parts** tooltip and accessible description explain sequential
  background work, faster later selection, longer imports, and session-cache use;
- viewport orbit, pan, zoom, reset, render modes, overlays, geometry colors, and geometry output
  are unchanged; the HUD remains compact and readable over the viewport;
- native open/save/folder dialogs remain Windows-owned and the native frame still snaps,
  minimizes, maximizes, and resizes normally.

## State and accessibility coverage

Capture empty, not-processed, processing, processed, and processing-error states, plus enabled,
disabled, hovered, focused, and selected controls. Confirm every lifecycle state
has a symbol and text as well as color. Check text at WCAG AA contrast, interactive boundaries
at 3:1, selection text readability, error/warning/success distinction, and complete keyboard
operation. In High Contrast, confirm DSTVER uses Windows system colors rather than its custom
accent palette.

Acceptance requires zero clipping or overlap, visible keyboard focus, no color-only status,
no unexpected workflow changes, and no light client chrome in Dark mode.
