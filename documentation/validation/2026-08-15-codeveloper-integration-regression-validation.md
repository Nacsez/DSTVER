# Co-developer integration and regression validation

Date: 2026-08-15

## Outcome

The co-developer's Workspace Parts and Parts List work was integrated into local `main` by a
clean fast-forward. Static review, focused regression suites, the complete local-fixture Release
suite, and a bounded executable launch found no geometry, rendering, countersink, overlay, STL,
STEP, parser, or background-processing regression.

The incoming implementation did contain one material performance risk: every file in a bulk
import rebuilt the complete grouped/sorted tree and reparsed metadata for every loaded part. The
integrated tree now caches metadata from immutable source snapshots and performs one presentation
rebuild after each import batch. A live STA regression proves that grouped rows, ordering,
expansion, and the displayed selection survive the deferred rebuild.

## Source identity and integration topology

| Role | Commit | Description |
| --- | --- | --- |
| Previous local/remote `main` | `9bb34e9` | PR #16 documentation merge |
| Incoming co-developer head | `6f36926` | Workspace Parts organization and Parts List aliases |
| Local integration hardening | `4195afb` | Batched presentation updates, metadata caching, diagnostics, and regressions |

PR [#17](https://github.com/Nacsez/DSTVER/pull/17) was one commit directly atop `9bb34e9`.
GitHub reported it mergeable, `git diff --check` was clean, both CI checks were green, and no
conflict resolution or history rewriting was required. The local branch was advanced with
`git merge --ff-only`.

This validation does not publish or merge the local hardening commit to `origin/main`; remote
publication remains a separate maintainer action.

## Integrated product changes

- Workspace Parts has persisted Group By, Sort By, direction, and clear-grouping controls.
- Group rows are collapsible and retain the same authoritative part items, lifecycle glyphs,
  displayed selection, action selection, and expansion identity across rebuilds.
- Parts List is a reusable, independent modeless taskbar window; reopening restores or activates
  the existing instance, and Settings temporarily retains modal interaction priority.
- Named Parts List folder aliases are persisted atomically, case-insensitively unique, and can be
  activated or removed without deleting a folder or NC1 source file.
- Parts List folder population runs off the UI thread with progress, cancellation, generation
  checks, and stale-publication suppression.
- Help, the design contract, UI validation guidance, settings, and changelog content were updated
  for the new behavior.

The incoming diff did not modify `Core/Geometry`, `Core/Rendering`, `Core/Export`, the parser,
project/dependency files, or installer files. Geometry-adjacent changes only replaced assumptions
about top-level tree rows with canonical recursive part enumeration so grouped parts remain valid
targets for status, reprocess, removal, and export commands.

## Local hardening

All three bulk import entry points—Open Files, viewport drag/drop, and Parts List import—now defer
Workspace Parts presentation until `FinalizeImportedNodesAsync`. The finalizer runs behind the
existing workspace-generation guard and before processing order creation or selection. Stable
metadata is reused until Reload & Reprocess explicitly replaces a source snapshot; removal and
Clear All continue to evict it.

Opt-in diagnostics now emit `[DSTV-PARTS-LIST-LOAD]` records for request generation, normalized
path, worker completion, stale-result suppression, UI dispatch/publication, cancellation, final
state, and exact exception type/message. The normal debug toggle remains off by default.

## Regression evidence

| Gate | Result |
| --- | --- |
| Incoming GitHub redistributable CI | 980/980 passed (`FixtureSource!=Local`) |
| Focused Workspace Parts / Parts List / alias / settings suite | 202/202 passed |
| Focused overlay / countersink / marking / geometry / import / export suite | 172/172 passed |
| Post-hardening live Workspace Parts / Parts List subset | 46/46 passed |
| Complete unfiltered Release test assembly | 1,065/1,065 passed |
| Locked restore and connected NuGet audit | Passed |
| Release build with warnings as errors | Passed; zero warnings and zero errors |
| Source application startup | Passed five-second bounded smoke with verified termination |

Complete machine-readable evidence:

`artifacts/validation/20260815-151416-974-p30416-6027be70/summary.json`

The complete run used the pinned .NET SDK `8.0.422`. Its test step took 235.41 seconds and included
the historical local NC1 fixtures that remote CI cannot redistribute. The harness recorded TRX,
console logs, SDK resolution, locked restore output, a binary build log, and executable smoke
evidence in the same ignored artifact directory.

### Validation-environment diagnosis

The first sandboxed focused run reported 15 Parts List failures/timeouts. Load-stage diagnostics
identified the exact cause as denied writes to the normal per-user WinForms layout file beneath
`%LocalAppData%\DSTVER\IniFiles`, not a source-folder read, alias, or async-publication defect.
The identical 202-test filter passed in six seconds with normal application permissions. This
incident was retained here so a future agent does not misclassify permission-isolation failures as
product regressions or discard the live-control tests.

## Remaining hands-on checks

Automated tests cannot replace observation on the release display driver and real shop/network
folders. Before publication, manually check:

1. Import a 250+ part job with grouping both off and on; confirm the viewport stays responsive and
   the final tree has no ungrouped rows.
2. Start a large Parts List scan and immediately switch aliases; confirm only the newest folder is
   published. A single in-progress `Directory.GetFiles` or `File.ReadAllLines` OS call cannot be
   interrupted mid-call, although the UI remains responsive and stale publication is blocked.
3. Reopen a minimized Parts List, restart with persisted aliases, remove an alias, and confirm the
   source directory and NC1 files remain untouched.
4. Exercise grouped/collapsed Remove, Reprocess, STL, and STEP commands while confirming that the
   displayed viewport part does not change unexpectedly.
5. Repeat the established I-beam, U-channel, angle, countersink, marking, overlay, and Cura/FreeCAD
   consumer smoke on the target release machine.

These are publication/UX checks, not known automated failures. The integrated source passed every
automated gate available in this checkout.
