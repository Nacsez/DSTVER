# Contributing to DSTVER

DSTVER interprets manufacturing files, so correctness and traceability take priority
over accepting more input or producing more geometry.

## Before changing code

1. Read `AGENTS.md`, `documentation/DESIGN_CONTRACT.md`, and
   `documentation/PROJECT_STATUS.md`, followed by the relevant architecture/standards documents.
2. State the user-visible outcome, non-goals, capability cell or internal contract affected,
   and the existing behaviors that must remain unchanged.
3. Identify redistribution-safe synthetic cases or authorized local fixtures that prove the
   behavior and its failure path.
4. For parallel work, communicate file ownership in the active issue, pull request, or team
   channel. Give parser, geometry-builder, renderer, and shared `MainForm` integration files one
   active owner at a time.

The detailed impact map, debugging evidence, collaboration protocol, and handoff checklist are
in `documentation/TEAM_DEVELOPMENT_GUIDE.md`.

## Safety rules

- Never guess unresolved DSTV diagram semantics. Preserve the raw source and emit a
  stable source-linked blocking diagnostic.
- Every manufacturing operation must be applied exactly once or carry one blocking
  accounting record.
- Legacy or display-only meshes may be displayed but are never certified or exported through
  authoritative canonical routes.
- Manufacturing lines come from semantic/topological ownership, not triangle adjacency.
- Faceted STEP (Beta) is a topology-gated display/visualization route. Analytic, parametric, or
  fabrication-certified STEP remains deferred behind its separate representation and consumer
  gates.
- Do not weaken a validator, tolerance, status, or export gate just to make a fixture pass.

## Fixture and data handling

Do not commit customer/project NC1 files, generated exports, screenshots, raw logs, or
standard mirrors without confirmed redistribution rights. Files below ignored local
fixture/evidence directories remain local. Prefer minimal synthetic cases containing no
project identity or proprietary geometry.

NC1 fixed-field whitespace is meaningful. Do not trim, reflow, or normalize fixture rows;
respect `.gitattributes`.

## Validation

At minimum, before handoff:

```powershell
dotnet restore DSTVER.sln --locked-mode
dotnet build DSTVER.sln -c Debug --no-restore -warnaserror
dotnet build DSTVER.sln -c Release --no-restore -warnaserror
dotnet test tests/DSTVER.Tests/DSTVER.Tests.csproj -c Release --no-build --filter "FixtureSource!=Local"
```

Run focused tests while developing and the bounded runner at a phase gate. Local fixture
tests must be run where the authorized fixture set exists. Record exact commands, counts,
commit, SDK, fixture hashes, timings, and unresolved risks.

No test passes solely because output is nonempty, a triangle count changed, or a screenshot
looks plausible.

## Changes and review

- Keep commits single-purpose and do not mix generated artifacts with source.
- Update architecture, behavior, evidence, and process documentation in the same series
  as the implementation it describes.
- Update the installed Help when a visible label, task sequence, expected result, or recovery
  path changes. Write for a first-time user and define specialized terms before using them.
- Call out compatibility changes, new diagnostics, tolerance changes, and capability-cell
  promotions explicitly.
- In the pull request, identify protected design contracts, exact automated commands/counts,
  fixture provenance, manual checks, documentation impact, and remaining risk.
- Do not push, tag, publish, or rewrite history unless that action is separately authorized.

## Contribution license

Unless you explicitly mark a submission as **Not a Contribution**, any contribution
intentionally submitted for inclusion in DSTVER is provided under the Apache License 2.0,
without additional terms or conditions, as described by section 5 of `LICENSE`.
