# Contributing to DSTVER

DSTVER interprets manufacturing files, so correctness and traceability take priority
over accepting more input or producing more geometry.

## Before changing code

1. Read `documentation/audits/2026-07-09/IMPLEMENTATION_STATUS.md` and the relevant
   architecture/standards documents.
2. State the capability cell or internal contract affected by the change.
3. Identify the source fixtures or safe synthetic cases that prove the behavior.
4. For parallel work, claim file ownership in `WORK_SESSION_LEDGER.md`; one owner at a
   time applies to parser, geometry-builder, renderer, and `MainForm` integration files.

## Safety rules

- Never guess unresolved DSTV diagram semantics. Preserve the raw source and emit a
  stable source-linked blocking diagnostic.
- Every manufacturing operation must be applied exactly once or carry one blocking
  accounting record.
- Legacy or display-only meshes may be displayed but are never certified or exported through
  authoritative canonical routes.
- Manufacturing lines come from semantic/topological ownership, not triangle adjacency.
- STEP remains experimental until its separate ADR/interoperability gate passes.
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
- Call out compatibility changes, new diagnostics, tolerance changes, and capability-cell
  promotions explicitly.
- Do not push, tag, publish, or rewrite history unless that action is separately authorized.

## Contribution license

Unless you explicitly mark a submission as **Not a Contribution**, any contribution
intentionally submitted for inclusion in DSTVER is provided under the Apache License 2.0,
without additional terms or conditions, as described by section 5 of `LICENSE`.
