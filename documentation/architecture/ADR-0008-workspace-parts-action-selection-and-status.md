# ADR-0008: Workspace Parts action selection and retained status evidence

- Status: Accepted for public beta
- Date: 2026-08-11

## Context

Workspace Parts originally used one AntdUI tree selection for both the displayed document and
the target of every command. That made a group action inherently capable of changing the
viewport and reintroduced selection-driven processing. Appended lifecycle labels also consumed
most of the narrow pane, while a processing error exposed no durable explanation from its row.

The application already owns selection-independent keyed processing, one retained result per
loaded source/options identity, source-linked diagnostics, topology-gated beta export, and
atomic destination writes. The workspace interaction must reuse those owners instead of adding
a second processing or export pipeline.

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

Automated tests lock native mouse-up modifier/range/toggle behavior, stable display selection, right-click
targeting, removal safety, shared context/ribbon routes, retained-payload batch export, unique
disclosure-suffixed destinations, SVG shape contracts, blocker deduplication/source context,
dialog/button sizing, final-presentation issue projection, and the absence of appended row labels.
Manual review must cover real Ctrl/Shift/Ctrl-drag input, one genuine display omission, and a batch containing two exportable parts
plus one blocked or unprocessed part at supported font, density, DPI, and theme combinations.

## Consequences

Users can prepare a command group without losing inspection context, filenames retain their
useful width, and blockers become actionable. Batch commands remain constrained by retained
identity and export preflight rather than mutating selection to reuse single-document UI state.
The custom action-selection paint and AntdUI hit-testing seam are therefore protected by live
STA tests and must be re-audited when the AntdUI dependency changes.
