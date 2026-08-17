# ADR-0007: Workspace surface and canonical face commands

- Status: Accepted for public beta
- Date: 2026-08-11
- Amended: 2026-08-11 - pane controls retain arrow artwork in every icon mode
- Amended: 2026-08-16 - orbit and zoom use bounded DPI-aware input smoothing

## Context

The main window accumulated two redundant surfaces: a timestamp-only Import Queue below the
loaded-part list and a third inspector tab containing the same export actions as the command bar.
They reduced viewport space without owning processing state or an otherwise unavailable
workflow. At the same time, hiding a side pane required manipulating a narrow splitter control,
and the six canonical face views were discoverable only through the viewport context menu.

This work must preserve the interaction contracts already stabilized elsewhere: background
processing and retained results are independent from selection, render and Overlay state are
orthogonal, camera target and zoom survive a face snap, reviewed command icons and responsive
spacing remain authoritative, and export preferences remain available in Settings.

## Decision

The main workspace has three primary regions:

1. a full-height **Workspace Parts** pane containing the loaded session;
2. the viewport; and
3. a two-tab **Header Info** and **DSTV** inspector.

The timestamp-only Import Queue surface is removed. This does not remove or rename the internal
part-processing queue, pre-render batch progress, generation guards, retained-result cache, or
footer progress presentation. The inspector's duplicate Export tab is removed; **Screenshot**,
**Export STL**, and **Export STEP** remain command-bar actions, while persisted format, folder,
and filename preferences remain under **Settings > Export**.

Compact checked left- and right-pointing pane-arrow utilities are always placed immediately before Help.
They show or hide Workspace Parts and the inspector respectively, have descriptive accessible
names and dynamic tooltips, and are not candidates for the normal command overflow menu. The
reviewed artwork uses mirrored panel arrows without redundant visible captions in every icon
mode; None uses the Small text-relative arrow size, and Command Search always uses the descriptive names. Each
pane retains its last useful expanded width. Visibility and expanded widths are stored in the
versioned workspace layout, scaled between source and target DPI, and clamped so both the
viewport and restored pane remain usable. A hidden pane is fully collapsed; the persistent
upper-right utility is its single reveal control, so no unexplained edge rail remains.

The command bar contains a **Faces** dropdown between **Reset View** and **Render Mode**, ordered
Top, Bottom, Left, Right, Front, Back. The ribbon menu and viewport right-click menu dispatch the
same six hidden commands and the same camera-navigation implementation. A face command changes
orientation while preserving the current target and zoom. **Reset View** remains the only action
that restores the fitted home camera.

The session-only context action is labeled **Remove Part** in both Workspace Parts and the
viewport. It removes the loaded entry and its owned in-memory work without modifying or deleting
the source file.

Panel visibility and face navigation are presentation operations. They must not change the
selected part, invalidate or enqueue geometry, discard retained results, alter render or Overlay
state, or move the camera except for the explicitly selected face orientation.

### Amendment: persistent pane-arrow affordance

The initial implementation used visible L/R captions when normal command artwork was set to
None. Fit-and-finish review found that this changed the meaning and visual language of the same
controls across modes. The pane controls are therefore an explicit exception to the global None
setting: the mirrored arrows remain present in None, Small, and Large, while accessible names,
dynamic tooltips, and Command Search carry the complete action text. This amendment supersedes
the earlier caption fallback without changing pane ownership or persistence.

### Amendment: bounded camera-input smoothing

Raw left-drag orbit and mouse-wheel zoom deltas enter one short-lived camera-motion accumulator.
Orbit input is converted from device pixels to logical pixels before the established sensitivity
is applied. Each frame consumes a bounded portion of the pending request, then drains the exact
remainder and stops. This is presentation smoothing, not momentum: there is no inertia, no drift
after input settles, and no change to the total rotation or exponential zoom requested by the
input stream. Reset View, a canonical face command, part rebinding, and shutdown cancel pending
motion before applying their explicit state.

Camera ticks invalidate the viewport without rebuilding geometry. HUD work is coalesced with the
smoothed update rather than forcing a complete layout pass for every raw pointer packet.

## Validation contract

Automated regression tests must lock:

- absence of the timestamp Import Queue and inspector Export controls while retaining processing
  infrastructure, ribbon exports, and the Settings Export preferences;
- the two inspector pages and full-height Workspace Parts layout;
- pane-arrow placement, checked state, descriptive accessibility, persistent artwork behavior,
  responsive square sizing, stable icon state, and exclusion from overflow;
- round-trip persistence of collapsed state and expanded widths, including legacy layouts and
  cross-DPI clamping;
- Faces placement and exact six-item order;
- the exact **Remove Part** label and its session-only, source-preserving behavior; and
- identical command IDs and camera behavior from the ribbon and context-menu entry points;
- exact orbit/zoom input conservation through the bounded accumulator, with no pending motion
  after settlement or explicit camera-state replacement; and
- DPI-equivalent orbit behavior and viewport-only invalidation during smoothed motion.

Manual viewport checks must exercise all four panel-visibility combinations, drag/hide/restore
both pane widths, reopen with each combination persisted, compare every face command through both
menus, and repeat at supported font, density, DPI, and theme settings while parts are processing.
Orbit and zoom through both short and continuous gestures at 100%, 150%, and 200% DPI; movement
must remain continuous, stop promptly with the input, and never coast or snap through fixed stages.

## Consequences

The viewport receives more usable space and common layout/navigation actions are easier to
discover without duplicating domain behavior. The panel arrows are intentionally compact and
remain available in every icon mode, while tooltips, accessibility metadata, Help, and Command
Search carry their full meaning. Future UI
work must extend the shared command and workspace-layout contracts instead of introducing a
second face mapping, a second export surface, or a new visible processing-history pane.
