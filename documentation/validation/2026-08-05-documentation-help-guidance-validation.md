# Documentation, contributor guidance, and Help validation

Date: 2026-08-05

## Outcome

The repository now contains clone-local contributor/agent guidance, one current design contract,
a concise project-status page, an explicit DSTV source policy, a development workflow, and a
pull-request evidence checklist. Broken dependencies on workflow files outside the Git clone
were removed. The July audit set is retained as clearly marked historical input rather than a
live specification.

The installed Help knowledge base was rewritten as a first-user learning path. It keeps the
fully local article tree and search while adding task prerequisites, ordered steps, expected
results, recovery guidance, beginner vocabulary, semantic page structure, relative type/layout,
High Contrast/focus handling, table captions/scopes, and natural-language search synonyms. The
current UI labels and render/Overlay/marking/processing/export contracts remain intact.

## Source and scope

- Validated source commit: `e715d6c1ef4d4e575d13561e9fe2789c4bf8df68`
- Parent baseline: `f4b256c16e97f36fefeedb52a1fdff334e9172f2`
- Configuration: `Release`
- SDK: `.NET SDK 8.0.422`, selected from the pinned user-local host
- Changed product payload: `Resources/Help/` only; no application code, package version,
  installer definition, dependency, geometry, rendering, processing, or export implementation
  changed.

## Automated evidence

Focused Help/guidance integration before the clean checkpoint passed 33/33 tests. It covered:

- clone-local guidance files and exact-case Markdown link resolution;
- strict UTF-8/current terminology and compiled UI-contract synchronization;
- offline article/search completeness and local link/fragment resolution;
- one current navigation entry, semantic main/skip structure, unique IDs, captions/scoped table
  headers, relative heading hierarchy, and forced-color CSS;
- novice queries including `open nc1`, `rotate model`, `delete part`, `save image`,
  `blank screen`, `text backwards`, `cannot export`, `icons too big`, and
  `why is processing slow`; and
- retained processing, render-mode, Overlay, marking, settings, and beta-export Help language.

The canonical clean-commit gate then ran:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\validation\Invoke-BuildSmoke.ps1 -Configuration Release -SkipNuGetAudit
```

Retained local summary:

`artifacts/validation/20260805-091648-235-p42848-004d23cc/summary.json`

| Gate | Result |
| --- | --- |
| SDK resolution | Passed; pinned 8.0.422 user-local host |
| Locked restore | Passed |
| Release build | Passed with zero warnings and zero errors |
| Complete local test assembly | 681/681 passed |
| Application startup smoke | Passed; alive for five seconds and intentionally terminated |
| Process cleanup | Passed |
| Total bounded duration | 168.28 seconds |

The ignored run directory contains environment/restore/build/test/startup logs, the MSBuild
binary log, a 681-test TRX, and the machine-readable summary. Raw evidence and authorized local
fixtures remain uncommitted under the project provenance policy.

## Network advisory result

Two connected-audit attempts were made before the clean offline gate, including an escalated
retry. In both cases locked restore completed, but the local environment could not load
`https://api.nuget.org/v3/index.json`. The runner correctly promoted `NU1900` to a
warning-as-error build failure and retained the failure summaries under run IDs
`20260805-091146-875-p38412-76897b9a` and
`20260805-091221-731-p39220-3d920bba`.

`-SkipNuGetAudit` is therefore disclosed above rather than reported as a connected advisory
pass. Networked GitHub CI remains required before merge, and a publication release candidate
still requires a connected advisory result against its exact dependency/source state.

## Remaining manual checks

No installer was rebuilt and no package version changed for this documentation/Help-only pass.
Before a publication candidate, open the installed Help with F1 at minimum/default window sizes,
8 pt and 18 pt, Compact and Comfortable density, and the required Light/Dark/High Contrast/DPI
matrix. Confirm keyboard focus/skip behavior, sidebar reflow, table scrolling, search, and live
theme updates in the target WinForms browser host. These target-renderer checks remain governed
by [`../UI_VALIDATION_CHECKLIST.md`](../UI_VALIDATION_CHECKLIST.md).
