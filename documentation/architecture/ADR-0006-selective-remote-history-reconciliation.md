# ADR-0006: Selectively reconcile divergent remote history

- Status: Accepted
- Date: 2026-08-05
- Local protected baseline: `9919f274144a4e6cf6be9ff6b9d58c6810d6675a`
- Remote contribution: `b42b939b4bef7bf400cec4f895a9f4dc945e3c3e`
- Merge base: `c6e81edcc88a8ee05347f0245c5c8ec2fa2306f1`

## Context

Development continued in separate environments after the shared `c6e81ed` checkpoint. The
validated local line accumulated ten beta.2 through beta.5 commits. The remote line accumulated
one 1,825-line workspace-controls commit touching 33 paths, 23 of which were also changed on the
local line.

The remote commit contains useful independent features, but it is based on superseded behavior:

- the surface render mode and contour overlay are coupled through the former X-ray mode;
- geometry and text markings are gated with the contour overlay;
- processed parts may be labelled `APPROXIMATE`;
- ribbon artwork is selected through a Simplified/Full system rather than the reviewed PNG
  None/Small/Large system;
- UI, processing, Parts List, and Help files predate the beta.3 through beta.5 regression fixes.

A normal merge or cherry-pick would therefore make obsolete content appear as ordinary
non-conflicting changes and would not protect the validated behavior.

## Decision

Record the remote commit as a second parent through an ancestry-only merge using Git's `ours`
merge strategy. Verify that merge commit `89dec1beebd2d2e0d0366f4894ea6b8100a5fae3`
has a tree identical to the protected baseline. Reimplement accepted changes afterward as small,
reviewable commits against the current architecture. Do not rebase, squash, force-push, or hide
either line of development.

The following remote work is accepted and adapted:

- an opt-in planar directional-arrow orientation widget, with the existing clickable cube as
  the unchanged default;
- nearest canonical-face reporting as an optional HUD detail;
- separate default STL and STEP export destinations;
- Project Explorer Up/Down navigation and a right-click **Remove from workspace** action that
  never deletes a source file;
- a right-click viewport **Reset View** action that distinguishes a click from a pan gesture;
- a targeted AntdUI 2.4.3 Best Fit correction that clears stale user-width overrides before
  measuring columns;
- the isolated DSTV inspector designer correction that converts a logical 10-point font to
  96-DPI device units without importing the remote form or layout.

The following remote work is deliberately not transplanted:

- the obsolete combined X-ray/Overlay rendering implementation;
- the render-mode-matched cube path, which couples the widget to an obsolete shader contract;
- the Simplified/Full icon system and its icon substitutions;
- wholesale MainForm, Parts List, Settings, Help, changelog, or designer replacements;
- stale `APPROXIMATE` labels and stale Help descriptions.

Equivalent remote font/ribbon/Settings sizing changes are retained only where the current local
implementation does not already provide a stronger responsive contract.

## Protected integration invariants

Every selective port must retain these existing contracts:

1. Translucent Blue, Light Grey, Colored Faces, and Metal Material remain the only part surface
   modes.
2. Overlays independently controls only visible and hidden contour evidence.
3. Geometry and text markings remain visible in every surface/Overlay combination.
4. The reviewed PNG icons and None/Small/Large text-relative sizing remain authoritative.
5. Multi-part background processing, selection independence, retained results, and cache keys
   remain unchanged.
6. Parts List mouse range selection remains scroll-aware through mouse-up.
7. The offline searchable knowledge-base Help shell remains authoritative.
8. New settings default to the beta.5 presentation and normalize unsupported values with a
   diagnostic.

## Consequences

Both histories remain visible and Git considers the outside commit reconciled. Selected behavior
is easy to review because each implementation diff is based on beta.5 rather than on conflict
resolution across obsolete files. A future contributor can determine exactly which outside ideas
were accepted, adapted, superseded, or rejected without reconstructing the divergence manually.

The directional-arrow widget is display-only and does not provide an invisible cube hit target.
Classic cube face picking remains available whenever the default widget is selected. The planar
arrow presentation describes the four X/Y directions explicitly; it does not claim front/back
Z arrows.
