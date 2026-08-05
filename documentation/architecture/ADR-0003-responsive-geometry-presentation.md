# ADR-0003: Responsive Geometry Presentation and Session Reuse

Date: 2026-07-25
Status: Partially superseded by ADR-0004

ADR-0004 replaces decision 4's selection-driven cancellation, decision 5's 8-entry/256 MiB
retention policy, and decision 6's reselection ownership model. The nominal-preview,
off-UI-thread computation, generation-safe publication, GL-thread boundary, and diagnostic
principles in this record remain accepted. The original text below is retained as decision
history.

## Context

The topology-faithful I-section path can require several seconds for Boolean construction and
validation. The release UI previously performed that CPU work from `glControl_Paint`, so the
WinForms message loop could not repaint its PROCESSING state or accept input. Selecting a part
that had already been processed also discarded its result and repeated the same construction.

The exact topology path resolved a long-running geometry defect and is a release invariant. A
performance change must wrap that path; it must not replace, simplify, or bypass its geometry
and validation gates.

## Decision

1. The UI publishes a coherent nominal profile within the first render opportunity. This is
   explicitly a fast preview: it does not populate `currentGeometryResult`, does not create a
   processed document status, and cannot enable STL or STEP export.
2. Detailed canonical/validated geometry runs through `GenerationWorkCoordinator` on a worker
   thread. `DstvGeometryBuilder` receives the generation cancellation token. A single exact-build
   semaphore prevents rapid selection changes from saturating the machine.
3. Only CPU data crosses the worker boundary. Triangle flattening, feature-edge derivation, overlay
   separation, and other `PreparedRenderMeshBuffers` packing run on the worker. OpenGL object
   creation/upload and drawing alone remain on the GL/UI thread. The coordinator's locked
   publication callback performs only a small pending artifact assignment.
4. Publication requires the current generation and UI request version. Selecting or clearing a
   different part cancels the previous generation; stale completion cannot replace the current
   viewport.
5. Completed detailed presentations are retained in a bounded in-memory LRU (8 entries,
   256 MiB). The byte weight conservatively includes retained display meshes, prepared render
   buffers, diagnostics/accounting, and canonical topology/index structures when present. The
   key includes full source SHA-256, parser/presentation schema, tessellation segments,
   validated-solid mode, and the applicable canonical algorithm version. Camera, theme, and
   render mode are not geometry inputs.
6. Normal reselection uses the completed session cache. Explicit **Reload & Reprocess** bypasses
   it, even when source bytes are unchanged. Changed bytes or geometry options naturally miss.
7. The status strip uses honest staged text plus an indeterminate progress bar while the expensive
   stage has no linear unit count. The explorer, camera, render-mode controls, resizing, and file
   selection remain available.
8. Timings, cache decisions/evictions, cancellation, stale publication, mesh counts, CPU packing,
   and GL upload duration are written to the diagnostic stream. Setting
   `DSTVER_OVERLAY_DEBUG=1` enables the file-backed diagnostic log in Release as well as Debug;
   `DSTVER_OVERLAY_DEBUG_LOG_PATH` selects a file or directory.

## Consequences

- The proven detailed geometry remains byte/input deterministic and topology-gated.
- The application remains responsive during multi-second construction and immediately shows the
  selected profile's overall form.
- Reopening a processed part during the same application session does not recompute it.
- Cache scope is deliberately session-only. The first open after restarting the application
  remains a cold build. A persistent disk cache is intentionally deferred until a versioned,
  checksummed binary contract and corrupt-input bounds are designed and topology-revalidated.
- Pure CPU render-buffer packing is already worker-side. The UI thread performs only the required
  OpenGL object creation and upload; its duration is logged separately.

## Required regression evidence

- Paint contains no canonical or `DstvGeometryBuilder.Build` call.
- Nominal preview never enables export.
- A -> B stale A publication is rejected.
- Reselection is a cache hit; forced reload rebuilds.
- Source SHA, tessellation, mode, schema, or algorithm changes invalidate the cache.
- Cold and cached detailed artifacts have identical mesh/topology identity.
- Manual heartbeat: orbit, resize, change render modes, and select another file during HEB400
  processing without a Not Responding interval.
