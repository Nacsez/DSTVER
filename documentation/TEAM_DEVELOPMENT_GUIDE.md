# Team development guide

Last updated: 2026-08-11

This is the clone-local workflow for maintainers, contributors, and coding agents. It replaces
older machine-specific workflow notes that lived above the repository and could not be followed
from a fresh checkout.

## 1. Orient before editing

Read, in order:

1. [`../AGENTS.md`](../AGENTS.md) for repository-wide operating rules;
2. [`DESIGN_CONTRACT.md`](DESIGN_CONTRACT.md) for user-facing non-regression requirements;
3. [`FOUNDATION.md`](FOUNDATION.md) and the relevant accepted
   [ADR](architecture/README.md) for the affected subsystem;
4. [`DSTV_SOURCE_POLICY.md`](DSTV_SOURCE_POLICY.md) for any NC1 semantic decision; and
5. current implementation and regression tests.

Start with `git status --short --branch` and preserve work you do not own. Check remote/history
only when needed for the task. A remote implementation based on an older UI is input for review,
not a replacement for current files.

Frame the work in four sentences: the user-visible outcome, non-goals, affected pipeline stages,
and contracts most likely to regress. For a bug, also write the shortest repeatable action
sequence and the expected/actual result before changing code.

## 2. Map impact through the pipeline

| Area | Current entry points | Evidence to inspect first |
| --- | --- | --- |
| Source/parse | `Core/Domain/SourceSnapshot.cs`, `Core/Parsing/DstvPartParser.cs` | parser, source-contract, lexeme tests |
| Semantics/accounting | `Core/Semantics/`, `Core/Domain/OperationAccounting.cs` | semantic and operation-accounting tests |
| Geometry/topology | `Core/Geometry/DstvGeometryBuilder.cs`, `Core/Geometry/Topology/` | profile/feature, topology, fixture regressions |
| Presentation | `Core/Rendering/ViewportPresentationContract.cs`, `RenderMesh.cs` | viewport, rendering, orientation tests |
| Background work | `UI/Forms/MainForm.GeometryProcessing.cs`, `Core/Execution/` | queue/cache/processing integration tests |
| Main UI/state | `UI/Forms/MainForm.*.cs`, `UI/Controls/ProjectExplorerTree.cs`, `Infrastructure/Settings/UiLayoutMetrics.cs` | UI contract, layout, command, persistence tests |
| Workspace Parts status/actions | `UI/Forms/MainForm.PartStatus.cs`, `WorkspacePartStatus.cs`, `PartBlockersDialog.cs`, `ProjectExplorerInteractions.cs` | `WorkspacePartStatusTests`, `ProjectExplorerNavigationTests`, `CommandBarDropDownAffordanceTests`, `ThemedDialogLayoutTests` |
| Parts List | `UI/Forms/PartsListForm.cs`, `PartsListViewLogic.cs` | view-logic and live AntdUI integration tests |
| Help | `UI/Forms/HelpForm.cs`, `Resources/Help/` | Help shell/content/link/search tests |
| Export | `Core/Export/` | eligibility, preflight, read-back, consumer evidence |
| Package/release | `tools/validation/`, `tools/release/`, `installer/` | runner/release configuration and layout tests |

Search for all consumers of a setting, state enum, render flag, cache key, or diagnostic before
renaming it. UI behavior is often split across partial `MainForm` files; shared state belongs in
`MainForm.State.cs`, while each partial should own a focused workflow.

## 3. Implement in reviewable slices

Prefer this order when several layers change:

1. define or extend the domain/state contract;
2. implement parsing or computation without UI coupling;
3. wire presentation and persistence;
4. add focused regression tests;
5. update Help/design/architecture documentation; and
6. run the full applicable gate.

Keep source-derived data immutable where possible. Background jobs publish only when identity
and generation still match. UI selection is an observer of work, not its owner. Never weaken a
topology validator, tolerance, diagnostic, lifecycle transition, or export gate just to make a
fixture pass.

For a UI change, test live transitions, not only startup defaults. A form that fits at 12 pt can
still retain stale minimum sizes after 18 pt -> 8 pt. A button that has an icon at rest can still
lose it when toggled. A processed model can still flicker if a selection path publishes a
transient state. Encode those effect chains in tests when practical.

Workspace Parts has two related but independent concepts. An unmodified single selection owns
the displayed viewport/inspector part; Ctrl-click, Shift-click, and Ctrl-drag build an action
group for Remove Part, Reprocess, STL, and STEP without changing that display selection. Do not
drive `SelectItem` while iterating a batch. Right-click inside the group preserves it; right-click
outside collapses to and displays that one target. The keyboard Menu key and Shift+F10 must open
that same context menu for the current group without mutating selection. A batch export may proceed when any target is
eligible, then must independently preflight and report the skipped or blocked remainder. Rows
keep the filename free of appended status text and use scalable vector state glyphs with matching
tooltip/accessibility text. Replace the state glyph with the orange warning triangle only when
processing has no usable display geometry or when a source feature is genuinely absent from the
final displayed presentation. Do not use it for successful preview-applied/canonical evidence or
for export/certification gates; retain those as logs, reports, and technical gate results.
**View Blockers** is visible only for exactly one affected target and must expose the code, source context,
effect, and next step. Keep user-facing language focused on visual reference rather than direct
manufacturing, approximation, perfection, or certification claims.
SI/KO/PU markings rendered as viewport overlays use `DisplayedOverlaySourceLines` for that UI
projection. Do not convert them to applied/preview-applied solid operations: export excludes
overlays, and `OperationAccounting` must preserve that technical truth.

Dropdown affordances and modal footer captions are measured layout content. In particular,
Faces owns a small downward caret in its measured caption; do not restore an unreserved control
arrow. Confirmation and details buttons must derive their minimum width and height from the
current font, density, and DPI instead of fixed caption assumptions. Popup/default buttons share
the application lifecycle palette: verify neutral actions such as Cancel through hover and press
in both themes rather than adding a one-dialog color exception.

Normal contour overlays are physical-presentation evidence. Preserve the pre-feature
`ProfileBoundarySourceMesh` for validation/dimensional comparisons and use the
topology-faithful `FeatureEdgeSourceMesh` to derive rendered feature boundaries. Only operations
committed to `SolidMesh` may contribute normal `BO`/`AK`/`IK`/`SC` contours. Keep blocked or
unapplied source intent in the immutable source, operation disclosure, diagnostics, and opt-in
logs; do not recover it by drawing a viewport ring or path.

## 4. Diagnose with evidence

Capture enough evidence that another contributor does not have to manually rediscover the
failure:

- source identity/hash and fixture provenance;
- exact actions, selected settings, theme, font/density/DPI, and window state;
- lifecycle transitions, work identity/generation, cache decision, and cancellation reason;
- parse/build warnings and source-linked diagnostics;
- expected and actual geometry/presentation/export result; and
- relevant screenshot, trace, exported consumer result, or bounded runner artifact.

Verbose diagnostic logging is welcome when it explains causality. Keep it structured, opt-in
for high-volume paths, bounded, free of customer content where possible, and outside tracked
directories. Existing overlay tracing is documented in [`BUILD_VALIDATION.md`](BUILD_VALIDATION.md).
Do not swallow exceptions or replace a precise failure with a generic “something went wrong.”

## 5. Work safely in parallel

Partition work by subsystem and give each shared file one active owner. Communicate ownership in
the active issue, pull request, or team channel; the repository does not depend on an untracked
machine-local ledger. Typical conflict hotspots are:

- `UI/Forms/MainForm.State.cs`;
- `UI/Forms/MainForm.Rendering.cs`;
- `UI/Forms/MainForm.GeometryProcessing.cs`;
- `Core/Domain/DstvModel.cs`;
- `Core/Geometry/DstvGeometryBuilder.cs`; and
- `Core/Parsing/DstvPartParser.cs`.

Merge foundational contracts before their consumers: domain/parser, then geometry/render, then
UI/settings, then integration documentation. Tests should accompany the slice they protect,
not arrive later as an unrelated merge. Before handoff, report changed files, behavior and
compatibility consequences, exact test commands/results, remaining manual checks, and known
risks.

## 6. Validate in layers

During development:

```powershell
dotnet test .\tests\DSTVER.Tests\DSTVER.Tests.csproj -c Release --filter "FullyQualifiedName~RelevantTests"
```

Before handoff, use the bounded runner:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\validation\Invoke-BuildSmoke.ps1 -Configuration Release
```

The runner performs pinned/locked restore, warnings-as-errors build, bounded tests with retained
TRX/hang evidence, startup smoke, process cleanup, and a machine-readable summary. Use the
redistributable filter when authorized local fixtures are unavailable. Run the applicable
manual scenarios in [`UI_VALIDATION_CHECKLIST.md`](UI_VALIDATION_CHECKLIST.md) for UI,
OpenGL, gesture, accessibility, and live-state changes.

Release packaging uses [`RELEASE_PACKAGING.md`](RELEASE_PACKAGING.md) and is a separate gate.
Do not manufacture a new version number merely to test ordinary code, documentation, or Help.
Do not treat `-AllowDirty` output as an immutable publication release candidate.

## 7. Keep documentation current

Documentation is part of the implementation:

- change `DESIGN_CONTRACT.md` only for a deliberate maintainer-approved product decision;
- add/supersede an ADR for long-lived architectural choices rather than rewriting history;
- update `FOUNDATION.md` when the code-backed architecture or capability boundary changes;
- update installed Help whenever visible labels, steps, expectations, or recovery paths change;
- update `UI_VALIDATION_CHECKLIST.md` when a regression needs a repeatable manual gate;
- add an `Unreleased` changelog entry for a user- or contributor-visible change; and
- record release/consumer evidence under `documentation/validation/` only when that run occurred.

Links must resolve from a fresh clone. Do not document files, launchers, artifacts, or settings
that exist only on one workstation. Historical records should remain intact and dated; if they
contain superseded terms, link readers to the current contract instead of silently editing the
old evidence.

## 8. Review, commit, and publish

Review `git diff --check`, the full diff, and `git status` before staging explicit paths. Keep
commits coherent and exclude generated build/release evidence. A pull request should describe
the problem, solution, protected contracts, validation evidence, manual checks, documentation
impact, and remaining risks.

Building locally does not authorize a tag, GitHub Release, installer publication, history
rewrite, or force push. Follow [`../RELEASE_POLICY.md`](../RELEASE_POLICY.md) and obtain explicit
maintainer authority for publication actions.
