# ADR-0004: Selection-Independent Multi-Part Processing

Date: 2026-08-04
Status: Accepted for public beta
Supersedes: the selection/cancellation and eight-entry retention policy in ADR-0003

## Context

ADR-0003 moved detailed geometry off the WinForms thread and introduced a nominal preview and
bounded session cache. Its foreground-oriented coordinator still treated the selected document
as the owner of the only geometry job. The optional **Pre-render all imported parts** workflow
therefore selected every tree node in turn, and a user selection cancelled the work that the
batch was trying to preserve. The eight-entry cache also guaranteed eviction when a batch
contained more than eight parts. A cache hit was presented as `PROCESSING` until the next
OpenGL paint, producing a visible processed-to-processing-to-processed flicker.

The detailed topology algorithm and its validation gates remain release invariants. This
decision changes scheduling, ownership, presentation, and retention only.

## Decision

1. Detailed CPU work is owned by a keyed queue whose key is the loaded `FileNode` and whose
   immutable identity includes the full source SHA-256, parser/presentation contract, geometry
   options, and algorithm versions. One detailed job runs at a time. Enqueuing the same key and
   identity returns the existing task/result rather than rebuilding it.
2. Batch warming never changes `projectTreeView.SelectItem`. It enqueues work directly and
   awaits the actual tickets rather than polling selected-document state or OpenGL painting.
   Overlapping import entry points add their key/revision tickets to one aggregate ledger;
   duplicate tickets are counted once, empty batches cannot invalidate live progress, and each
   completion updates the footer as it actually arrives. The footer reports completed/total
   progress while normal navigation remains enabled. Removing a workspace part abandons every
   retained ledger revision for that key before its queue work is cancelled. The denominator and
   failure count therefore describe only parts that remain loaded, and a late cancellation cannot
   resurrect abandoned progress or be reported as a processing failure.
3. Selection controls viewport publication only. It may subscribe to work that is already
   queued or running, but it does not cancel another part's useful CPU work. Publication still
   requires the current node, immutable identity, queue revision, and viewport request version.
4. Nominal parsing/preview preparation is deduplicated per node/revision on a short worker path
   that is not queued behind the long detailed-geometry lane. Selecting even the last item in a
   large batch can therefore receive a prompt nominal preview. Only prepared CPU buffers cross
   to the UI thread; OpenGL upload remains on that thread.
5. A successful detailed payload is retained by its keyed entry for as long as that part and
   identity remain loaded. This is the authoritative no-rebuild guarantee. The shared LRU is a
   secondary cross-node/content reuse layer, enlarged to 64 entries and 768 MiB; its eviction
   cannot invalidate an authoritative result retained by a loaded node.
6. Cache/retention lookup happens before any selected lifecycle transition. Selecting a retained
   result binds it directly without publishing `PROCESSING`. Tree-node state is updated for the
   originating node, including non-selected success or failure, and is never inferred solely
   from the foreground document.
7. Remove Part, Clear All, source replacement, geometry-option identity change, explicit
   Reprocess, and application shutdown cancel or replace the corresponding queued/preview work
   and release retained results. Reprocess forces a new revision even when source bytes are
   unchanged. Snapshot refresh is guarded by a per-node monotonic request generation; the
   command is disabled while that node is being captured, and removal, clear, settings
   invalidation, or shutdown rejects a late disk-read completion. A node is never labelled
   `PROCESSED` after its authoritative result is released, including when a retained payload
   completed without usable geometry.
8. Source snapshot capture, parsing, nominal buffer preparation, detailed construction, and CPU
   render-buffer packing execute away from the UI thread. The canonical engine currently has
   cancellation boundaries immediately before and after its synchronous call; this may delay
   its worker lane's cancellation but cannot block the WinForms message loop.
9. Queue transitions, revisions, preview publication, cache decisions, batch counts, stale
   publication rejection, failures, timings, and OpenGL upload duration remain available in the
   diagnostic stream.
10. Queue identity is invalidated before preview dictionaries are cleared. A newly built cache
    value registers an exact-reference rollback for the small interval between cache insertion
    and the queue's final success commit. Cancellation cannot leave an unpublished secondary
    cache entry, and rollback cannot delete a newer replacement stored under the same key.

## Consequences

- The explorer selection, viewport controls, and other commands remain usable during a large
  import, and a background result cannot take over the selected viewport.
- Every successfully processed loaded part is immediately reusable without another CPU build or
  a false processing transition.
- Retained-memory use now scales with the successfully processed parts that remain loaded. This
  is intentional for the opt-in pre-render contract and is disclosed in Settings. Users release
  that memory by removing parts or clearing the workspace; persistent disk caching remains out
  of scope.
- Several nominal previews can briefly prepare concurrently when the user navigates rapidly.
  They are short, identity-guarded tasks and share their result with the detailed job for the
  same node/revision.
- OpenGL painting is no longer a completion condition for the import batch. It remains the final
  presentation boundary only for the selected document.

## Required regression evidence

- Pre-render at least 12 parts without a batch-driven selection change.
- Enqueueing/selecting the same identity repeatedly performs one detailed CPU execution and
  returns the same retained result.
- Selecting a queued tail item starts its prompt preview independently of the detailed lane.
- Rapid A/B/C navigation cannot cancel useful work or publish A/B into C.
- A non-selected failure changes only its originating node; no node remains stuck in
  `PROCESSING` after a terminal outcome.
- Explicit Reprocess replaces only the selected revision; source/options changes invalidate the
  identity; Remove Part, Clear All, and shutdown cancel and release the applicable work.
- Double-invoked Reprocess performs one snapshot read, and a read completed after node removal,
  Clear All, settings invalidation, or shutdown cannot attach or queue work.
- Overlapping imports contribute all unique key/revision tickets to one footer total, report
  out-of-order completions immediately, and an empty overlapping import leaves progress intact.
- Removing a subset during active pre-render immediately removes all of those keys' revisions
  from the footer while unrelated work continues. Removing the final tracked key hides progress;
  late cancelled-ticket completions are rejected and do not add failures.
- Cancellation between a geometry cache store and queue success removes only that exact
  unpublished presentation; a newer same-key presentation remains cached.
- A retained selection does not emit a `PROCESSED -> PROCESSING -> PROCESSED` transition.
- Orbit, resize, render-mode changes, and selection remain responsive during an injected slow
  detailed build.
