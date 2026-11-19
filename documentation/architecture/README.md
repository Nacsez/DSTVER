# Architecture Decisions

Last updated: 2026-11-19

Architecture decision records (ADRs) capture decisions that affect certification,
interoperability, packaging, or long-lived public contracts.

| ADR | Status | Decision |
| --- | --- | --- |
| [ADR-0001](ADR-0001-canonical-solid-engine.md) | Partially superseded by ADR-0009 | Retain managed prismatic topology. ADR-0009 retires fabrication and analytic exchange promotion. |
| [ADR-0002](ADR-0002-topology-gated-beta-mesh-exchange.md) | Accepted for public-beta display export | Gate beta STL/faceted STEP on one immutable closed-manifold mesh and identify both as reasonable display/visualization approximations. |
| [ADR-0003](ADR-0003-responsive-geometry-presentation.md) | Partially superseded by ADR-0004 | Preserve the validated topology algorithm while presenting nominal geometry immediately and processing detailed geometry off-thread; ADR-0004 replaces its selection/cancellation and retention policy. |
| [ADR-0004](ADR-0004-selection-independent-part-processing.md) | Accepted for public beta | Make multi-part work independent of tree selection, retain one authoritative result per loaded identity, and publish only identity/revision-safe previews or detailed results. |
| [ADR-0005](ADR-0005-orthogonal-render-modes-and-overlays.md) | Accepted for public beta | Keep the four surface render modes independent from contour visibility and keep geometry/text markings visible in every presentation state. |
| [ADR-0006](ADR-0006-selective-remote-history-reconciliation.md) | Accepted | Preserve both divergent histories through an ancestry-only merge, then reimplement accepted remote features as reviewable changes against the validated beta.5 contracts. |
| [ADR-0007](ADR-0007-workspace-surface-and-navigation-commands.md) | Accepted for public beta | Use a full-height Workspace Parts pane, a two-tab inspector, persistent pane-arrow controls, and one shared six-command route for ribbon and viewport face navigation. |
| [ADR-0008](ADR-0008-workspace-parts-action-selection-and-status.md) | Accepted for public beta | Separate the displayed part from the Workspace Parts action group, use retained per-part evidence for compact status/blocker presentation, and batch commands without selection-driven processing. |
| [ADR-0009](ADR-0009-visual-exchange-and-platform.md) | Accepted | Visual fidelity governs the viewport and exchange. Maintain .NET 10 LTS with OpenGL 4.6 Core and a 3.3 Core fallback. |

An accepted ADR can be superseded by a later ADR, but must not be silently rewritten
after implementation depends on it.
