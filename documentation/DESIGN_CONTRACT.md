# Product and UI design contract

Last updated: 2026-11-20

This document is the current non-regression contract for DSTVER's public-beta experience. It
turns design intent into reviewable behavior so a future contributor can improve one area
without accidentally undoing another. Accepted ADRs provide deeper rationale; dated audit and
validation documents remain evidence, not a newer specification.

## Inspecting a physical source line

The DSTV table binds one-based rows to the displayed part, source SHA-256 and published geometry revision. BO rows identify displayed bore and slot boundaries. AK and IK rows identify the preceding segment ending at that row, including its tessellated arc. A first point is a locator. SC and marking rows use their surviving boundaries or drawn strokes. A block header combines its mapped members. Omitted, ambiguous and textual rows clear geometry emphasis and give a reading status.

Numbered-plane operations resolve against the most recent definition of that number. The UI uses original physical line numbers for selection and diagnostics, including files with interspersed comments. A notch instruction selects the associated relief boundary. A cut that removes a bore also removes its inspection target.

Inspection preserves camera orientation, selection and ordinary overlay settings while navigating. Frame feature is explicit. Hiding the DSTV panel hides emphasis. A new file or changed snapshot invalidates it. Screenshots are clean by default and can explicitly include a highlight. Temporary inspection geometry stays outside STL and STEP.

## Product posture

DSTVER helps a user inspect DSTV/NC1 source, understand a part, review processed geometry, and
create faceted exchange models for communication. It must distinguish source truth, processing
state, visible presentation, diagnostics, and export eligibility instead of blending those
concepts together.

The accuracy target for viewing, organizing, and exchanging a part is a reasonably faithful
visual representation. Validated STL (Beta) and Faceted STEP (Beta) use the same processed mesh
and disclose omitted source operations. Fabrication certification, machine control, and analytic
STEP are outside the product scope. Feature and workflow selection belongs to the next review.
[Architecture decision](architecture/ADR-0009-visual-exchange-and-platform.md)

## Language and lifecycle states

The normal UI and installed Help use exactly four processing states:

| State | Meaning |
| --- | --- |
| `NOT PROCESSED` | The source is loaded but detailed processing has not completed. |
| `PROCESSING` | A detailed result is actively being built for that part identity. |
| `PROCESSED` | Processing completed and produced a usable review model. |
| `PROCESSING ERROR` | Processing did not produce a usable detailed result; diagnostics explain why. |

Those are document-lifecycle states used by the HUD/footer. Workspace Parts also has a distinct
`DISPLAY ISSUE` glyph override. A hard processing failure is both a `PROCESSING ERROR` and a
display issue; a processed part with a known final-presentation omission remains `PROCESSED` in
the document lifecycle but receives the orange Workspace warning. Do not present these as two
competing fourth lifecycle states.

Do not append “approximate” to a part or processing state and do not use it as a normal badge.
Fidelity, unapplied operations, topology blockers, and export limitations belong in precise
diagnostics and export reports. Stable internal diagnostic codes and serialized beta-exchange
markers may retain compatibility terminology; they are not user-facing lifecycle labels.

Status is never conveyed by color alone. Text, symbols, tooltips, and accessible descriptions
must agree. A selected document and its visible geometry must not disagree with the Project
Explorer status.

Workspace Parts keeps the filename uncluttered and represents the lifecycle with a scalable
shape as well as color: a grey outlined square means not processed, a yellow circle means
processing, and a green square means processed. An orange warning triangle replaces the normal
state glyph only for a display issue: processing produced no usable display geometry, or a source
feature is known not to be represented in the final displayed presentation. It is not a general
diagnostic, canonical-state, export-eligibility, or certification indicator. Hover and
accessibility text name every state. **View Blockers** exposes the stable code, source
location/context when available, effect, and suggested next step for one affected part.

Processing that successfully produces a usable presentation remains `PROCESSED`, including when
internal accounting records preview-applied or canonical details. Export preflight, operation
disclosure, and certification-related diagnostics remain internal evidence and export gates; they
must not make the ordinary Workspace Parts row orange. The application and its exchange outputs
are visual-reference tools, not direct manufacturing instructions; keep the technical contracts
precise without turning normal user-facing language into approximate, perfect, or certification
claims.

Viewport-only SI/KO/PU markings are presentation evidence, not solid-mesh evidence. Track the
source rows covered by those overlays separately from `GeometryBuildResult.OperationAccounting`.
The row can remain green when the marking is visible, while STL/STEP disclosure must continue to
report that overlays are excluded and must never call them `preview-solid` results.

## Responsive application layout

All application-owned surfaces support:

- integer font sizes from 8 through 18 pt;
- Compact and Comfortable density;
- 100%, 150%, and 200% Windows display scaling;
- System, Light, Dark, and Windows High Contrast application chrome; and
- their supported window states plus live setting changes without restarting.

These are functional configurations, not visual suggestions. Text must never be silently cut
off. A constrained surface must measure and resize, wrap, scroll, or move whole commands into a
stable overflow menu. Alerts, banners, footer progress, tabs, forms, tables, filters, HUD text,
and status rows must preserve their meaning at every supported size. Controls must be able to
shrink again after an 18 pt Comfortable to 8 pt Compact transition.

Keyboard focus is visible; logical Tab order, Enter, Escape, shortcuts, High Contrast system
colors, and screen-reader names/descriptions remain usable. The Settings window keeps a normal
native sizable frame and resize grip so edge/corner resizing and Windows snap remain available;
its maximize and minimize commands may remain disabled. Every Settings tab must also keep all
content reachable by scrolling when the window is constrained at every supported font, density,
and DPI. Native Windows file/folder dialogs and the main application frame retain their normal
resize, snap, minimize, and maximize behavior.

## Ribbon commands and artwork

The command ribbon presents a complete icon/text block centered vertically within each button.
Buttons use measured content and spacing rather than fixed offsets that happen to fit one font.
When width is constrained, a whole secondary command moves to the **More** menu in stable order;
captions are not truncated into ambiguous fragments.

The same final-caption measurement applies to modal footers and remaining AntdUI command rows.
Normal, hover, pressed, toggled, and disabled states own explicit foreground/background pairs;
custom accents may change those pairs, but must not make a caption blend into its surface. This
is a shared popup contract rather than a per-dialog exception: default/neutral actions such as
**Cancel** retain readable hover contrast in both Light and Dark themes.

Only reviewed repository PNG artwork is authoritative. Light/dark variants and their recorded
hashes/dimensions are protected by the asset regression gate. The icon setting has three
choices:

- **None**: no command image, with the full action still visible and operable for normal commands;
  the two compact pane utilities are the deliberate exception and keep their mirrored arrows;
- **Small**: approximately two-thirds of adjacent rendered text height; and
- **Large**: approximately one-and-a-half times adjacent rendered text height.

Transparent padding may be normalized at render time without rewriting the source PNG. An icon
must not disappear because its command is toggled, hovered, focused, or disabled. Do not revive
the superseded Simplified/Full icon system or substitute unreviewed remote artwork. See
[`ASSET_PROVENANCE.md`](ASSET_PROVENANCE.md).

Dropdown affordances are included in measured command content. In particular, **Faces** uses a
small downward caret and never AntdUI's unreserved right arrow, which can overlap the caption at
large fonts or when command icons are hidden.

## Appearance and settings

System, Light, and Dark control application chrome. The viewport background is independent and
offers Theme, Black, White, Light Gray, Dark Gray, Light Blue, and Dark Blue. Changing render
material, contour visibility, or viewport background must not mutate either of the other two.

Settings use a live isolated preview; **Cancel** leaves the owning workspace unchanged and
**Save** applies the complete validated snapshot. Persistence is versioned and atomic. Invalid
or legacy values normalize to a documented fallback with diagnostic evidence rather than
causing partial settings or startup failure. Form values are written from an isolated candidate;
the shared runtime snapshot changes only after MainForm reloads a successful file, so a failed
write followed by Cancel cannot leak partial settings into the workspace.

The tabs are **Appearance**, **Paths**, **Export**, and **Options**. Options is the single home
for reverse viewport zoom, optional DSTV line numbers, multi-part pre-rendering, and the
default-on viewport legend. Do not restore the removed compact-command-bar, status-hint, or
reset-layout checkboxes, or split Options back into Interaction and Workspace. The viewport
legend preference controls only the upper-left View/Mode/Overlay/Distance/Selection/State card;
it never affects geometry, contour overlays, markings, the orientation widget, or footer.
Mouse-wheel input anywhere in Settings scrolls the current tab and must not increment, cycle,
or otherwise change a hovered dropdown value. Separate dropdown popup windows remain part of
this rule even when they extend beyond the form, and sub-notch precision deltas accumulate to
normal Windows wheel steps instead of being amplified.

Command-bar density follows the Compact/Comfortable application-density setting and responsive
overflow only; there is no second hidden compact-bar command. Informational footer messages are
shown consistently rather than remaining governed by an inaccessible legacy preference. Old
configuration keys may still be read and preserved for backward compatibility, but they do not
control these retired behaviors.

The pre-render option is followed by a visible information glyph and explains its tradeoff:
parts are processed sequentially in the background, later selections are faster, imports can
take longer, and retained session results consume memory. Settings also preserve independent
default STL and STEP export folders, workspace pane state, icon size, density, font, theme,
viewport background, orientation widget choice and size, the optional nearest-face indicator,
the default-off **Sort Group By Fields** preference, and the screenshot and filename preferences
described under Export below. That preference only allows the Workspace Parts sort direction to
reverse property-group headers; it does not enable grouping or change part selection.

## Workspace Parts, side panels, Parts List, and file safety

Workspace Parts selection belongs to the user. Import and background processing never drive it
to advertise work happening elsewhere. The displayed part and the action group are deliberately
separate. An unmodified click or Up/Down navigation selects one part and changes the viewport and
inspector. Ctrl-click toggles individual action targets, Shift-click selects a contiguous range
from the anchor, and Ctrl-drag adds several targets without changing the displayed part. A
right-click inside a group preserves it; a right-click outside the group predictably targets and
displays that one part. The keyboard Menu key and Shift+F10 open the same action menu for the
current group without changing either selection owner.

Workspace Parts provides compact, theme-safe **Group By**, **Sort By**, and
**Ascending/Descending** controls beside its heading. They remain usable with an empty workspace
and wrap onto a second header row when font, DPI, density, or pane width cannot fit them without
clipping. Group By permits exactly one property at a time: Order Identification, Drawing
Identification, Phase Identification, Piece Identification, Steel Quality, Profile, or Code
Profile. **None**, selecting the checked property again, and the white X in the conditional red
clear control all remove grouping without changing the chosen sort. Each new grouping starts as
collapsed `Property: Value` headers; each header expands independently, and unavailable values
use `(Not specified)`.

Sort By offers Filename, every grouping property, Quantity Of Pieces, Length, Weight By Meter,
and Painting Surface By Meter. Quantity Of Pieces and the three measurement fields compare as
numbers; all other values compare case-insensitively as text, with deterministic ties. The
direction toggle reverses parts within the flat list or within each group. Group headers remain
ascending unless the default-off Options setting **Sort Group By Fields** is enabled, when the
same direction also applies to them. New and invalid layouts fall back to no grouping, Filename,
descending. Group field, sort field, and direction persist in the versioned workspace layout;
sorting, reversing, importing, or reprocessing preserves expansion for surviving groups, while
choosing another grouping field creates newly collapsed groups.

The loaded-part collection remains canonical and independent of the tree hierarchy. Property
headers are navigation containers, not display selections or action targets, and rebuilding the
presentation retains each part row, lifecycle glyph, displayed-part identity, action group, and
processing state. Up/Down and Shift ranges traverse visible expanded part rows only. Collapsing
a property group hides its rows without discarding an existing action selection. Ctrl-click,
Shift-click, Ctrl-drag, right-click, Menu key, Shift+F10, removal, reprocessing, and batch export
retain their established behavior whether the list is flat or grouped.

**Remove Part**, **Reprocess**, **Export STL**, and **Export STEP** operate on the current action
group from either the ribbon or Workspace Parts context menu. Removing entries remains
session-only and never modifies or deletes NC1 source files. Batch reprocessing recaptures and
queues each selected source without cycling the viewport. Batch export reads retained processed
payloads directly, asks for one folder, independently preflights each mesh, writes atomically,
chooses non-colliding disclosure-suffixed names, and reports completed, skipped, blocked, and
failed counts. **View Blockers** appears only for one targeted part that actually has blockers.
**Clear All** first opens a themed confirmation that explains the session effects and that source
files stay on disk. Cancel performs no mutation. Confirming clears Workspace Parts immediately,
releases its owned processing/results, and never deletes an NC1 source file.

The former timestamp-only Import Queue is not part of the workspace surface. Workspace Parts
uses the full left-pane height. Compact checked left- and right-pointing pane-arrow utilities
immediately before Help show or hide Workspace Parts and the right inspector, respectively.
Their mirrored, theme-safe arrows remain visible in None, Small, and Large modes; None uses the
Small text-relative arrow size instead of falling back to an L/R caption. The glyphs remain
present across hover, checked, and disabled states. Both entry points preserve
the last useful expanded width, persist visibility through the versioned workspace layout, clamp
invalid or cross-DPI restored dimensions safely, and never unload the selected part or affect
background processing. The right inspector contains only Header Info and DSTV; screenshot, STL,
and STEP actions remain first-class command-bar actions rather than a redundant inspector tab.
The DSTV tab is intentionally a full-height, source-ordered line table with an optional line-number
column. It has no Search/filter header or separate Line Information panel. During the current
English-only product phase, the application installs its English AntdUI localization provider
before any form is created so built-in Undo, Redo, Cut, Copy, Paste, Delete, and Select All menus
remain in English. Setting the process culture alone is not this contract.

Parts List supports pointer drag to select a contiguous range, including while the table scrolls
under a stationary pointer. Hit testing uses the live scrolled content coordinate system through
mouse-up; the committed range must not jump or collapse afterward. Ctrl/Shift and keyboard
selection, double-click import, sorting, filters, column visibility/order/width persistence, and
Best Fit remain compatible. Best Fit clears AntdUI's stale manual-width override before it
remeasures and fails open with opt-in diagnostic evidence if that compatibility seam changes.

Parts List is one ownerless, modeless top-level window per main workspace. Its standard native
frame shows the application logo beside **Parts List**, participates in the taskbar, and retains
normal minimize, maximize, resize, and saved-window-layout behavior. Import and double-click
import leave it open and do not block interaction with MainForm. Invoking **Parts List** while the
window already exists activates that instance; a minimized instance restores maximized, and an
obscured instance comes to the front. Settings remains the higher-priority modal workflow:
MainForm is its owner and any open Parts List is explicitly disabled until Settings closes, with
Cancel and failed saves retaining their established no-mutation behavior. Closing MainForm closes
its Parts List window cleanly.

The right side of the Parts List command row contains, from left to right, a **Use Alias**
checkbox, one persisted-name dropdown, **+**, and **-**, opposite the existing table commands.
Creating an alias requires a unique nonblank name and an existing normalized folder; settings are
updated atomically, so a failed write does not add it to the live catalog. Choosing a dropdown
entry alone selects it without changing folders while **Use Alias** is off. Checking **Use Alias**
refreshes the table from the selected alias and uses that effective folder for imports without
changing the default `PartsPath`; changing the selection while enabled refreshes to the new alias.
Unchecking it reloads the default Parts Path. **-** presents a Yes/No confirmation before removing
the selected saved shortcut; declining changes nothing, and confirmation never deletes the folder
or a source file. Alias controls remain theme-safe, keyboard accessible, measured from the active
font/DPI/density, and horizontally reachable rather than clipped at narrow widths. Folder aliases
survive restart, but the selected/active alias is a view choice rather than a replacement for the
default path. Initial and subsequent folder enumeration exposes the Parts List loading bar while
the table is being populated so long-running scans retain visible activity feedback.

## Background processing and retained results

Detailed geometry is CPU work performed away from the UI thread. The user can orbit, resize,
change presentation, and navigate among parts while a batch runs. The footer reports readable
completed/total progress without obscuring the current message or lifecycle state. Percentage
text receives at least its measured font height plus rendering safety. At constrained widths the
lifecycle and progress stage stack into dedicated rows, including character wrapping for a long
unbroken filename; widening restores the compact arrangement. Indeterminate work says `Working`,
while determined work shows a complete integer percentage.

Each loaded immutable source/options/pipeline identity owns its work and retained authoritative
result. Tree selection does not own or cancel that work. Required behavior:

1. Selecting a queued part promptly shows a coherent nominal preview while its detailed build
   continues.
2. A nominal preview is not `PROCESSED` and cannot enter the beta export routes.
3. Selecting a completed loaded part binds its retained detailed result directly. It must not
   flicker through `PROCESSING` or launch another CPU build.
4. Rapid A/B/C navigation cannot publish an old generation into the current viewport.
5. **Reprocess** deliberately replaces each targeted identity/result and preserves the displayed
   camera and selection. Remove, Clear All, identity changes, and shutdown cancel/release only
   their owned work. Remove Part also abandons every active batch-ledger revision owned by each
   removed key before cancellation: partial removal immediately shrinks the footer denominator
   while unrelated work continues, final removal hides progress, and late cancellation cannot be
   counted as a failure or recreate stale progress.
6. Cache eviction cannot revoke the authoritative result retained by a still-loaded part.

Detailed reasoning is in
[`architecture/ADR-0003-responsive-geometry-presentation.md`](architecture/ADR-0003-responsive-geometry-presentation.md)
and
[`architecture/ADR-0004-selection-independent-part-processing.md`](architecture/ADR-0004-selection-independent-part-processing.md).

## Processed solid geometry and operation evidence

The processed solid and normal inspection overlay are separate render buffers but one physical
claim. The overlay may show only stock and feature boundaries that exist in the displayed solid;
it is not an alternate source-intent preview. For every supported, unambiguous through `BO`
operation on a non-`B` profile:

1. the final processed solid contains a through-void across the intended local material wall;
2. that void remains present in every surface mode with **Overlays** either on or off; and
3. the operation is recorded as preview-applied only after the physical geometry is committed.

Entry/exit rings are useful inspection contours only after their corresponding material removal
survives into the displayed solid. A ring is never a substitute for material removed from the
solid and never proves that a `BO` operation was applied by itself.

A closed `AK` defines the retained outline on its referenced material wall. A closed `IK`
defines a void in that wall. Hollow sections must preserve a separately addressed opposing wall.
Round profiles use the developed external circumference, with periodic coordinates at the seam.
A custom `SO` uses its signed `PR` cross-section. If the source does not establish a section,
wall or exit for a cut, the viewer must identify the affected source rows. Source inspection,
STL and faceted STEP all use the accepted physical result.

For the recovery-enabled `I`, `U`, `M`, and supported `L` profile families, if the primary combined feature
build is rejected, the builder must attempt a printable nominal-wall recovery: rebuild coherent
nominal stock, apply each individually resolvable supported through `BO`, and accept the result
only when it remains one closed, consistently wound two-manifold component. Every other
unsupported or unapplied operation stays blocked with source-linked evidence, and the usable
recovery reports
`VALIDATED-SOLID-PREVIEW-PARTIAL`; it must not report the whole result as
`VALIDATED-SOLID-PREVIEW-BLOCKED`. The `L` recovery covers unambiguous through holes on the DSTV
Front face of the vertical leg and Bottom face of the horizontal leg, within each paired material
domain. Profile families outside that implemented recovery set retain their fail-closed validated
fallback.

Only actually committed operations may be counted as applied. An ambiguous, unsupported,
no-effect, or topology-invalid operation remains unapplied/blocked. Its source definition stays
available through the DSTV inspector, operation disclosure, source-linked diagnostics, and logs;
the normal overlay must not draw it as a ring or path. If no printable recovery can preserve the
supported physical work, the result fails closed rather than promoting an overlay into solid,
overlay, or export geometry.

Geometry processing preserves two deliberately different mesh roles. The pre-feature
`ProfileBoundarySourceMesh` remains stable stock for validation and dimensional comparisons. The
`FeatureEdgeSourceMesh` is topology-faithful to the displayed solid and is the renderer's source
for physical feature edges. A successfully integrated I-section `AK`/`IK` opening therefore
contributes its final-topology boundary to the overlay even though it is absent from the stock
snapshot. Consumers must not substitute the stock snapshot when a feature-edge source exists.

## Viewport presentation

Surface material, contour inspection, and fabrication markings are three separate concerns.

**Render Mode** cycles exactly four surface styles:

1. Translucent Blue;
2. Light Grey;
3. Colored Faces; and
4. Metal Material.

**Overlays** independently shows or hides inspection contours. In Light theme, visible contours
use high-contrast bright pink and hidden/X-ray evidence uses muted green. In Dark theme, visible
physical edges remain yellow and hidden/X-ray evidence uses muted blue. Color reinforces the
distinction but does not determine it: the visible pass uses unbiased,
strict depth testing, and near/far planes derive from the camera-projected scene AABB so changing
zoom cannot promote rear contours into the visible layer. It does not select a translucent mode,
change surface material, or own the markings. **Translucent Blue** retains its independent blue
surface palette; contour-color changes must never recolor that surface mode.

Every surface mode applies bounded, two-sided normal lighting. Light Grey, Colored Faces, and
Translucent Blue share a low-cost form tone while Metal Material retains its stronger diffuse and
view-responsive highlight. Surfaces whose normals differ from adjacent stock gain clear form
separation; this covers typical hole walls, cut walls, countersinks, and bevels without textures,
shadow maps, extra geometry passes, or semantic face tags. A coplanar prepared face continues to
rely on its physical depth and boundary contours rather than an invented semantic darkness.

KO/PU geometry markings and SI/Sn text markings remain visible in every one of the eight
surface/Overlay combinations. Their face, footprint, orientation, and readable handedness do
not move when presentation changes. Physical-feature contours must agree with coherent
stock/feature boundaries. An unapplied operation must retain explicit blocked accounting and
must not be presented in the normal physical overlay.
Unsupported fallback paths must not create diagonals, bowties, duplicate perimeters, or pretend
to be applied geometry.

Changing Render Mode or Overlays is presentation-only. It preserves selection, camera,
processing state, work queue, cached result, and geometry identity. **Reset View** is the only
command that restores the home orientation and fitted zoom; **Reprocess** preserves the current
review angle. See
[`architecture/ADR-0005-orthogonal-render-modes-and-overlays.md`](architecture/ADR-0005-orthogonal-render-modes-and-overlays.md).

## Camera interaction

Orbit and wheel-zoom input uses a short, bounded smoothing window to render intermediate camera
states without changing the final requested movement. The accumulator drains exactly, stops when
input settles, and provides no momentum, inertia, or post-input drift. Orbit deltas are normalized
from device pixels to logical pixels before sensitivity is applied, so the same physical drag has
consistent behavior across supported DPI settings. Reset, canonical face snaps, part rebinding,
and shutdown cancel any pending motion before applying their explicit camera state. Camera-only
input invalidates the viewport and never rebuilds geometry.

## Orientation widget

The Classic clickable cube is the default and retains face picking. Directional Arrows is an
optional display-only widget for all six `+X`, `-X`, `+Y`, `-Y`, `+Z`, and `-Z` model-space
directions. It does not provide an invisible cube target. Widget size is a persisted integer
from 1 through 5; level 3 is exactly the size used before this setting was introduced. The
nearest-face HUD line is another independent opt-in display aid and occupies a dedicated,
measured line so its full
Front, Back, Left, Right, Top, or Bottom label is not clipped. None of these settings follows
render material or changes geometry, camera controls, or overlay state.

## Viewport context menu

A right-button drag continues to pan the viewport and never opens a menu on release. A
right-click without a drag opens the themed viewport menu. **Remove Part** performs
the same session-only action as the Workspace Parts command. **Faces** contains Top, Bottom,
Left, Right, Front, and Back and snaps directly to that canonical view while preserving the
current target and zoom. **Reset View** remains the only action that restores the fitted home
camera.

When the window returns from a minimized state, remeasure the footer at the restored
width. The viewport and the two side panels must fill the space between ribbon and footer.

## Installed Help

F1 opens a bundled, searchable knowledge base that works without a browser, server, or network
connection. It is task-oriented documentation for a person who may not know DSTV, NC1, CAD
rendering terms, or DSTVER's workflow.

Every article should:

- begin with what the user can accomplish and any prerequisite state;
- explain unfamiliar terms at first use;
- give ordered steps with visible UI labels and a clear expected result;
- distinguish processing, presentation, diagnostics, and export concepts;
- include a practical recovery path where failure is likely; and
- link to the next relevant task without marketing claims or capsule-dashboard clutter.

The fixed grouped article tree, current-page indication, keyboard focus, readable line length,
semantic headings/tables, local search, and theme integration are part of the product. Every
article and local fragment must resolve inside the bundled Help directory. Search vocabulary
must include the labels a user sees in the application as well as common beginner phrasing.

The bundled articles are the manual shown in the viewer. Keep implementation matrices,
certification terminology and planning notes in engineering documentation. The source
block guide explains what the user can inspect and which records stay in the text.
Search results and article content must agree in the installed application.

## Export, installation, and legal posture

Export captures one immutable processed mesh and writes only after the relevant gate succeeds.
STL and faceted STEP use separate configured folders and exclude display overlays and unapplied
operations. A destination is replaced atomically only after successful serialization/read-back
where required. Reports retain source identity, units, topology, operation disclosure, and hash
evidence.

A normal single displayed selection uses the Windows Save dialog. A detached or multi-part
Workspace Parts action group uses one Windows folder dialog and one output per retained eligible
part. It never changes the displayed part. Existing files are preserved by allocating a
non-colliding name, and a partial result is reported as a warning rather than blanket success.

STL and STEP confirmations identify the part or count, representation and material
omissions before the user chooses a destination. Results show the outcome and destination
when available. Keep individual exceptions, diagnostics and checksums in a selectable,
scrollable **Details** view. A short summary must still flag failures and skipped parts.

The Settings **Export** tab stores a default screenshot type of PNG, JPEG, or BMP. Screenshot
export preserves the current captured framebuffer dimensions. File type remains a finite,
keyboard-accessible dropdown. Screenshot, STL, and shared STEP/STP naming controls are editable
dropdowns: presets provide safe starting points, and users may add literal prefixes, suffixes,
and separators around supported tokens. Loading, editing, saving, and reopening must preserve
custom text rather than a stale selected preset.

Naming masks use `{FILENAME}`, `{DATE}`, `{TIME}`, and all 26 NC1 header fields. Header tokens
cover source identity, material/profile information, dimensions/properties, cuts, and four
additional text fields; representative choices include `{ORDER}`, `{PIECE}`, `{PROFILE}`, and
`{TEXT_4}`. Date and time expand as `yyyyMMdd` and `HHmmss`; each blank header value expands as `NA`;
and the result is a sanitized basename rather than a path. A valid mask is nonempty, no
longer than 180 characters, contains at least one supported token, and contains no directory
separator, control character, malformed brace expression, or unknown token. Invalid form input
keeps Settings open and identifies the affected field. DSTVER retains ownership of file
extensions and the mandatory `validated-beta` STL and `faceted-beta` STEP disclosure suffixes,
which a naming mask cannot remove.

Release packages are Windows x64, self-contained, and built by the checked-in pipeline from a
clean immutable commit. The Inno installer must install/start/uninstall without downloading the
application or .NET runtime. It presents the OpenGL 3.3 driver requirement and may offer an
unchecked Windows Update action. Unsigned beta packages disclose their publisher/SmartScreen
expectation and ship project/dependency legal notices.

## Verification map

| Contract | Automated evidence | Manual evidence |
| --- | --- | --- |
| Processing identity/cache | processing coordinator, queue, cache, and integration tests | 12-part responsive batch scenario |
| Non-plate through holes | solid-axis/topology, operation-accounting, L/I/U/M recovery, and overlay-parity regressions | I/U holes and L Front/Bottom holes remain open in all surface modes with Overlays off |
| Render/Overlay independence | viewport presentation, final-topology feature-edge, and rendering regression tests | all eight presentation cells on marked geometry; no ring without a solid opening and no applied internal cut without its boundary |
| Text/contour geometry | orientation and fixture regression tests | outward-face reading plus hidden/visible orbit checks |
| Responsive UI/icons | layout metric, asset, settings, and form contract tests | full DPI/font/density/theme matrix, including Settings resize/snap and constrained-size scrolling |
| Parts List/Workspace Parts selection | view-logic and AntdUI integration tests | folder-table drag while scrolling; Ctrl/Shift/Ctrl-drag action groups stay independent from the viewport |
| Workspace status/blockers | status factory, SVG, dialog, context, and source-contract tests | hover every glyph; open a real source-linked blocker at small/large font and DPI |
| Offline Help | Help shell/content/navigation tests | F1, keyboard, search, minimum/default sizes |
| Settings | schema, migration, normalization, editable-mask, wheel-routing, and persistence tests | live preview, Cancel, Save, restart, Options/legend, custom export names |
| Export/package | preflight, serializer, naming, screenshot format, layout, legal, and release tests | screenshot format/dimension checks, consumer and disposable install/start/uninstall checks |

Use [`UI_VALIDATION_CHECKLIST.md`](UI_VALIDATION_CHECKLIST.md) for the complete manual matrix and
[`BUILD_VALIDATION.md`](BUILD_VALIDATION.md) for reproducible automated evidence.

## Changing this contract

A deliberate behavior change is allowed; an accidental regression is not. A change to this
contract requires:

1. an explicit maintainer decision and documented user outcome;
2. an ADR when the decision is architectural or long-lived;
3. implementation and regression tests in the same change;
4. updated installed Help and validation checklist where user behavior changes; and
5. recorded migration/compatibility consequences for settings, source, export, or packaging.
