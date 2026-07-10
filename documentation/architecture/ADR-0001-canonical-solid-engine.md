# ADR-0001: Canonical Solid Engine for the Certified Beta

- Status: Accepted for the `B`/`I`/`L` beta architecture
- Date: 2026-07-09
- Owners: lead engineering and QA
- Supersedes: none

## Context

DSTVER needs one validated canonical geometry representation for measurement,
manufacturing-edge ownership, display derivation, and STL export. The QA gate permits
an Open Cascade Technology (OCCT) adapter only if licensing, maintained bindings,
Windows x64 deployment, deterministic validation, analytic preservation, and
dimension-preserving round trips all pass. Production STEP additionally requires an
approved representation and an external interoperability matrix.

The repository now contains a managed, immutable, double-precision indexed topology,
a 0.05 mm dimensional tolerance context, stable topology identifiers/provenance, and
fail-closed topology validation. No OCCT binding or native packaging chain is present
in the pinned dependency graph.

## Bounded spike result

The spike is deliberately evaluated as an evidence gate. An untested criterion is a
failure to qualify, not an implied pass.

| Criterion | Evidence on 2026-07-09 | Result |
| --- | --- | --- |
| License and redistribution review | Candidate license material is identified in the QA handoff; project-specific notices and redistribution review are incomplete. | Not passed |
| Maintained .NET binding | No binding is selected, pinned, or represented in the locked dependency graph. | Not passed |
| Windows x64 packaging | No clean-machine native deployment artifact or loader test exists. | Not passed |
| Deterministic shape checks | The managed validator has deterministic corruption tests; an OCCT-backed equivalent has not run. | Not passed |
| Analytic preservation | No OCCT adapter result demonstrates retained planes, cylinders, cones, lines, and arcs from a source-linked feature model. | Not passed |
| Dimension-preserving round trip | No OCCT STEP round trip has been compared against topology, bounds, volume, and feature dimensions within 0.05 mm. | Not passed |

## Decision

Use the managed prismatic topology path for the certified beta. Isolate future engines
and CAD exporters behind explicit contracts, but do not add an OCCT runtime dependency
or expose production STEP in this milestone.

Legacy mutable meshes remain presentation-only compatibility adapters. They cannot be
promoted to canonical topology, certified, measured as authoritative, or exported by
the certified workflow.

The existing STEP curve-set writer is developer-only experimental output. It carries
no solid-manufacturing or interoperability claim and certified preflight always rejects
it.

## Consequences

- Canonical `B`, `I`, and `L` work proceeds using closed managed topology and the same
  validation contract used by export preflight.
- Certified STL can ship independently of STEP once topology and independent read-back
  gates pass.
- Production STEP remains a separate, later work package.
- This decision avoids introducing an unverified native deployment and licensing risk
  into the beta, but it also means analytic STEP is unavailable in the beta.

## Reconsideration gate

A superseding ADR may adopt OCCT only after a reproducible spike supplies all of:

1. selected binding/version, upstream maintenance evidence, license review, notices,
   and source-offer/redistribution obligations;
2. locked Windows x64 packages and a clean-VM load/unload test;
3. deterministic `B`/`I`/`L` construction and independent shape checks;
4. proof that analytic primitives and semantic ownership survive conversion;
5. AP242 or explicitly approved compatibility representation with explicit millimetres;
6. OCCT re-read, NIST-oriented validation, and the user-named commercial CAD matrix
   without repair prompts; and
7. bounds, volume, and feature dimensions within the recorded 0.05 mm tolerance.

Failure of any item retains this ADR's managed-path and deferred-STEP decision.
