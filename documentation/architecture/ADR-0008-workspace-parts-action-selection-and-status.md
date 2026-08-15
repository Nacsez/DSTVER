# ADR-0008: Workspace Parts action selection and retained status evidence

- Status: Accepted for public beta
- Date: 2026-08-11
- Amended: 2026-08-15 (property grouping and sorting)

## Context

Workspace Parts originally used one AntdUI tree selection for both the displayed document and
the target of every command. That made a group action inherently capable of changing the
viewport and reintroduced selection-driven processing. Appended lifecycle labels also consumed
most of the narrow pane, while a processing error exposed no durable explanation from its row.

The application already owns selection-independent keyed processing, one retained result per
loaded source/options identity, source-linked diagnostics, topology-gated beta export, and
atomic destination writes. The workspace interaction must reuse those owners instead of adding
a second processing or export pipeline. Property grouping and sorting must likewise remain a
presentation of the canonical loaded-part collection rather than making the visual tree its
owner.

## Decision

Workspace Parts has two related but distinct concepts:

1. `SelectItem` is the one document shown by the viewport and inspector.
2. The ordered action group is the set used by Remove Part, Reprocess, Export STL, and Export
   STEP.

An unmodified click and unmodified Up/Down navigation collapse to one item and may change the
display. Ctrl-click toggles one action item, Shift-click selects the contiguous visible range
from the anchor, and Ctrl-drag adds encountered rows. Those modifier gestures restore the prior
`SelectItem`, so they never load another part. Right-click inside the group preserves it;
right-click outside it targets and displays the clicked row. The keyboard Menu key and Shift+F10
open the same context menu for the current action group without changing either selection.

Compact **Group By**, **Sort By**, and **Ascending/Descending** controls belong to the Workspace
Parts header. Group By accepts one of Order Identification, Drawing Identification, Phase
Identification, Piece Identification, Steel Quality, Profile, or Code Profile; **None** and a
red clear-grouping X both restore the flat list. Sort By accepts Filename, all seven grouping
fields, Quantity Of Pieces, Length, Weight By Meter, or Painting Surface By Meter. Quantity and
the three measurement fields use numeric comparison; the other fields use case-insensitive text
comparison. Missing values are presented as `(Not specified)`, and deterministic filename and
source-order tie breakers keep equal values stable.

The initial and invalid-state fallback is no grouping with Filename descending. Grouping creates
collapsed, individually expandable `Property: Value` headers. Part direction applies within
each group; headers remain ascending unless the default-off Settings > Options preference
**Sort Group By Fields** is enabled, in which case the same direction applies to headers. The
group, sort field, and direction persist in versioned workspace-layout state. Changing the
grouping field creates newly collapsed groups; sorting, reversing, import, and reprocessing
preserve expansion state for groups that still exist.

Property group headers are navigation containers, never displayed parts or action-command
targets. Range and Up/Down navigation use visible expanded part rows; collapsing a header hides
but does not discard existing action targets. Presentation rebuilds retain the existing part-row
objects, display identity, action selection, lifecycle glyphs, and processing state. Thus the
word “group” in a property header does not weaken the separate action-group contract above.

Batch reprocess reloads each immutable source and queues its owned identity without walking the
tree selection. Batch STL/STEP reads only retained succeeded payloads, asks for one output
folder, and sends each candidate through the existing preview-export preflight/service. Existing
destinations are not replaced: a deterministic `_2`, `_3`, and later suffix is added before the
mandatory `validated-beta` or `faceted-beta` suffix. Each file is atomic, and the summary
separately counts completed, skipped, preflight-blocked, and failed work.

Each Workspace Parts row shows only its filename plus a scalable lifecycle glyph. The states
are differentiated by both shape and color: grey outlined square, yellow circle, green square,
and orange warning triangle. The triangle replaces the ordinary lifecycle symbol only when the
final displayed presentation has no usable geometry or the display projection says a visible
source feature was omitted or duplicated. Solid/export operation accounting remains authoritative
for the mesh. Viewport-only SI/KO/PU coverage is kept in a separate source-line set so a visible
marking does not become a false `preview-solid` export result. Parser, canonical, certification,
and export findings remain retained evidence and export gates; they do not make an otherwise usable
display orange. Hover/accessibility text names the state. **View Blockers** is present only for one
targeted affected part and displays stable code, stage, source context, effect, and next step in
a resizable, scrollable dialog.

## Validation contract

Automated tests lock native mouse-up modifier/range/toggle behavior, stable display selection,
right-click targeting, removal safety, shared context/ribbon routes, retained-payload batch
export, unique disclosure-suffixed destinations, grouping/sorting defaults and comparers,
collapsed headers and visible-row navigation, settings persistence, SVG shape contracts,
blocker deduplication/source context, dialog/button sizing, final-presentation issue projection,
and the absence of appended row labels. Manual review must cover all three header controls,
responsive wrapping, property grouping, real Ctrl/Shift/Ctrl-drag input across expanded groups,
one genuine display omission, and a batch containing two exportable parts plus one blocked or
unprocessed part at supported font, density, DPI, and theme combinations.

## Consequences

Users can prepare a command group without losing inspection context, filenames retain their
useful width, and blockers become actionable. Batch commands remain constrained by retained
identity and export preflight rather than mutating selection to reuse single-document UI state.
The canonical row collection and retained row objects let users change the list presentation
without changing those identities. The custom action-selection paint, visible-row traversal,
and AntdUI hit-testing seam are therefore protected by live STA tests and must be re-audited
when the AntdUI dependency changes.
