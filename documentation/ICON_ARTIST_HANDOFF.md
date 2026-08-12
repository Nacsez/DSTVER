# DSTVER icon and logo artist handoff

Last updated: 2026-08-11

This sheet defines the production files a visual designer must deliver to replace DSTVER's
current application mark and command artwork without changing the asset loader, project file,
or installer. The visual style may be redesigned, but filenames, canvas sizes, theme pairing,
semantic meaning, and validation requirements are integration contracts.

The complete drop-in set is **33 repository files**: one multi-resolution Windows icon, 28
runtime command PNGs, and four review-preview PNGs. Editable source files and licensing records
are additional handoff deliverables, but they are not runtime assets.

Two small UI symbol families are intentionally **not artist assets**. The Faces downward caret is
a measured text glyph, and the grey/yellow/green/orange Workspace Parts lifecycle symbols are
code-native scalable SVG strings with accessible text. They must not be added to the 33-file
delivery, baked into a command PNG, or replaced with fixed-size raster artwork. Redesigning
either family is a separate UI/accessibility change with its own font/DPI/theme validation.

There is currently **no separate wordmark, splash-screen image, About-page logo, installer
wizard banner/sidebar, website mark, or favicon consumed by this repository**. `DSTVER` text in
the application and installer is rendered as text, not loaded from an image. Brand explorations
for those future surfaces may be delivered in a clearly marked optional-concepts folder, but
they are not part of the 33-file drop-in set and must not be copied into the runtime asset paths.

## Delivery package

Provide two clearly separated folders in the artist handoff:

1. **Final exports** containing the 33 files listed below at their exact paths, names, sizes,
   and formats.
2. **Editable sources** containing vector masters, palette information, export settings, and
   the rights record. SVG is preferred for long-term portability; the original AI, Affinity,
   or other native file may also be included. Expand or document strokes, embed no linked
   resources, and convert any unavoidable lettering to outlines.

Do not place editable masters, working PNGs, alternate concepts, or contact-sheet drafts under
`Resources/BrandIcons`. The project publishes every file below that directory, and the asset
gate rejects unmanifested PNGs. Runtime exports are individual files, not a sprite sheet.

## Technical export requirements

### Runtime command icons

- File format: lossless PNG, 64x64 pixels, 32-bit RGBA, standard sRGB color space.
- Background: transparent. Do not draw a button tile, border, drop shadow, or theme background
  into a runtime icon.
- Source safety edge: keep every non-transparent pixel at least 6 pixels from each edge of the
  64x64 canvas. Anti-aliased edge pixels count as visible content.
- Theme geometry: each light/dark pair must have the same non-transparent alpha footprint and
  silhouette. Anti-alias coverage values may vary with color, but a pixel cannot be visible in
  only one theme. Change colors for contrast, not geometry, location, or scale.
- Optical alignment: center the recognizable visual mass, not merely its mathematical bounds.
  Use a consistent visual weight across the family.
- No embedded words or letters. DSTVER supplies captions, tooltips, accessible names, and future
  localization separately.
- Provide no hover, checked, focused, or disabled variants. The application deliberately binds
  the same approved PNG to every interaction state and communicates state through control
  styling.

The loader crops transparent outer margins in memory, makes the visible bounds square, and then
scales that result relative to rendered text. Transparent padding therefore cannot be used to
make one icon look smaller, larger, higher, or lower than another. The 6-pixel edge is an export
safety area; the silhouette itself must provide the intended apparent size and optical center.
Matching alpha geometry prevents a light/dark theme switch from changing the crop or making an
icon jump.

At runtime, **Small** targets two-thirds of adjacent text height and **Large** targets 1.5 times
text height; **None** does not load command art. The UI supports 8-18 pt fonts, Compact and
Comfortable density, and 100%, 150%, and 200% display scaling. Judge every symbol at raster
previews of 8, 12, 16, 24, 32, 48, and 64 pixels, not only at the 64-pixel master size.

### Windows application icon

Deliver one `Resources/AppIcon.ico` file containing these eight 32-bit color/alpha frames in a
single ICO container:

| Required frame | Primary review context |
| --- | --- |
| 16x16 px | small title bar, list, and shell surfaces |
| 20x20 px | intermediate Windows scaling |
| 24x24 px | intermediate Windows scaling |
| 32x32 px | title bar, Alt+Tab, and shell surfaces |
| 48x48 px | Windows Explorer and shortcuts |
| 64x64 px | larger shell surfaces |
| 128x128 px | high-DPI shell surfaces |
| 256x256 px | largest Windows icon presentation |

Optimize the small frames by hand so the mark remains recognizable at 16x16; do not rely only
on automatic downsampling from 256x256. Preserve smooth alpha edges and an optically centered,
unclipped silhouette. There is no separate light/dark ICO: the same mark must remain legible on
light, dark, and Windows High Contrast shell surfaces.

This one ICO is compiled into `DSTVER.exe`, extracted by all application-owned windows, used by
Start/Desktop shortcuts, referenced by the uninstaller display entry, and compiled into the
Inno Setup executable. The preview PNGs do not supply the executable or installer icon.

### Review previews

The four preview images are flattened, fully opaque 32-bit PNGs used to review the family. They
are pinned and published with the other brand assets, but the runtime command loader does not
read them.

| Exact path | Canvas | Required content |
| --- | ---: | --- |
| `Resources/BrandIcons/preview/app-preview.light.png` | 256x256 px | application mark on a representative light surface |
| `Resources/BrandIcons/preview/app-preview.dark.png` | 256x256 px | the same application mark on a representative dark surface |
| `Resources/BrandIcons/preview/toolbar-preview.light.png` | 798x606 px | labeled light-theme command-family review sheet |
| `Resources/BrandIcons/preview/toolbar-preview.dark.png` | 798x606 px | matching labeled dark-theme command-family review sheet |

Use current English UI labels in a review sheet. A preview must show the actual approved
exports rather than separately redrawn approximations. If the contact sheet cannot show every
utility at a readable size, identify omitted utilities explicitly in the sheet source notes.

## Exact runtime command inventory

Both paths in every row are mandatory. Filenames are the lookup keys used by the application.

| UI action and semantic intent | Light-theme export | Dark-theme export |
| --- | --- | --- |
| Open Files - select one or more NC1 files | `Resources/BrandIcons/light/open-file.png` | `Resources/BrandIcons/dark/open-file.png` |
| Parts List - browse/import from the parts table | `Resources/BrandIcons/light/parts-list.png` | `Resources/BrandIcons/dark/parts-list.png` |
| Settings - configure application preferences | `Resources/BrandIcons/light/settings.png` | `Resources/BrandIcons/dark/settings.png` |
| Remove Part - remove the targeted session entries, never delete their source files | `Resources/BrandIcons/light/remove-part.png` | `Resources/BrandIcons/dark/remove-part.png` |
| Clear All - clear all loaded session entries, never delete source files | `Resources/BrandIcons/light/clear-all.png` | `Resources/BrandIcons/dark/clear-all.png` |
| Reset View - restore the home camera; currently also serves Reprocess | `Resources/BrandIcons/light/reset-view.png` | `Resources/BrandIcons/dark/reset-view.png` |
| Render Mode - choose surface presentation; currently also serves Faces | `Resources/BrandIcons/light/cycle-render-mode.png` | `Resources/BrandIcons/dark/cycle-render-mode.png` |
| Overlays - toggle contour inspection, not surface material | `Resources/BrandIcons/light/toggle-overlays.png` | `Resources/BrandIcons/dark/toggle-overlays.png` |
| Export STL - write one or more eligible retained display models as validated-beta STL | `Resources/BrandIcons/light/export-stl.png` | `Resources/BrandIcons/dark/export-stl.png` |
| Export STEP - write one or more eligible retained display models as faceted-beta STEP | `Resources/BrandIcons/light/export-step.png` | `Resources/BrandIcons/dark/export-step.png` |
| Screenshot - capture the viewport | `Resources/BrandIcons/light/screenshot.png` | `Resources/BrandIcons/dark/screenshot.png` |
| Help - open the offline knowledge base | `Resources/BrandIcons/light/help.png` | `Resources/BrandIcons/dark/help.png` |
| Toggle left Workspace Parts pane - fixed left-pointing panel arrow | `Resources/BrandIcons/light/toggle-left-workspace-pane.png` | `Resources/BrandIcons/dark/toggle-left-workspace-pane.png` |
| Toggle right inspector pane - exact horizontal mirror of the left utility | `Resources/BrandIcons/light/toggle-right-inspector-pane.png` | `Resources/BrandIcons/dark/toggle-right-inspector-pane.png` |

Two current command IDs intentionally reuse reviewed artwork:

- `reload-reprocess` resolves to `reset-view`;
- `view-faces` resolves to `cycle-render-mode`.

A file named `reload-reprocess.png` or `view-faces.png` is **not** a drop-in replacement and will
not be loaded. Dedicated art for either action is welcome as an optional concept, but adopting it
requires a separate code, manifest, Help/contract, and regression-test change.

The two pane utilities are a special case: None, Small, and Large modes all show only the arrow.
None deliberately uses the Small text-relative arrow size instead of an `L`/`R` caption fallback.
Their symbols must therefore be understandable without an adjacent visible caption. Within each
theme, the right icon must be an exact pixel-for-pixel horizontal mirror of the left icon.

## Visual and accessibility acceptance

The professional redesign can establish a new style, but it must preserve these behaviors:

- A command is recognizable by silhouette at small size and in grayscale. Accent color may
  reinforce meaning but cannot be the only differentiator.
- Important icon strokes and boundaries target at least 3:1 contrast against their normal,
  hover, pressed, and selected button surfaces. Review light art on `#FFFFFF`/`#F3F3F3` and dark
  art on `#252526`/`#181818`, then exercise the real UI because hover and selection colors
  incorporate the user's accent preference.
- Light and dark exports represent the same metaphor and geometry. Avoid merely inverting a
  full-color raster if doing so changes familiar warning, removal, or export cues.
- Removal and clearing art must communicate session removal rather than destruction of the NC1
  file on disk.
- Overlays must read as contour inspection; Render Mode must read as surface presentation.
- The family remains crisp and unclipped with None/Small/Large settings, 8-18 pt fonts,
  Compact/Comfortable density, and 100/150/200% DPI.
- The unchanged raster remains present and understandable when its command is hovered, focused,
  checked, or disabled. Windows High Contrast receives no special raster export, so test the
  paired assets in both light and dark High Contrast configurations.

Accessible names and state descriptions remain application text, not image metadata. Include a
plain-language symbol-intent list with the source package so reviewers can compare each drawing
to the intended action.

## Ownership and source-delivery requirements

DSTVER is distributed under Apache-2.0. Before integration, the project must receive written
permission to modify and redistribute every delivered asset on terms compatible with that
license. The delivery record must identify:

- artist/rights-holder name and delivery date;
- project or contract identifier;
- the license grant or assignment document;
- every stock, font, brush, texture, reference, or third-party component used; and
- any attribution or NOTICE wording that the project must preserve.

Original work with no third-party visual components is preferred. Do not use protected product
marks, unlicensed stock icons, restricted icon-font glyphs, or generative source material whose
commercial/project licensing cannot be documented. Legal acceptance is a project-owner review;
this technical sheet does not replace the signed agreement.

## Repository integration and validation

The artist should not edit `Resources/BrandIcons/ASSET_MANIFEST.sha256`. After the project owner
accepts the visual review, the integrator replaces all approved files together and regenerates
the manifest from the accepted bytes. The manifest must contain exactly the 32 PNG paths, sorted
by repository-relative path, in this format:

```text
lowercase-64-character-sha256 *light/open-file.png
```

The panel arrows currently have a deterministic generator at
`tools/assets/Build-PanelToggleIcons.ps1`. If their design changes, update or formally retire that
generator in the same integration so it cannot overwrite the approved artwork with the old
shape. Hand-editing only the generated PNG pair is not maintainable.

Run the focused automated gate after replacing assets and updating the manifest:

```powershell
dotnet test .\tests\DSTVER.Tests\DSTVER.Tests.csproj `
  -c Release `
  --no-restore `
  --filter "FullyQualifiedName~BrandIconAssetTests|FullyQualifiedName~ModernCommandBarTests|FullyQualifiedName~WorkspacePanelRedesignTests|FullyQualifiedName~WorkspacePartStatusTests|FullyQualifiedName~CommandBarDropDownAffordanceTests|FullyQualifiedName~ThemedDialogLayoutTests|FullyQualifiedName~DocumentationGuidanceTests"
```

Then run the repository's bounded validation before handoff:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass `
  -File .\tools\validation\Invoke-BuildSmoke.ps1 `
  -Configuration Release
```

Manual visual review must cover:

- System, Light, Dark, and both light/dark Windows High Contrast presentations;
- None, Small, and Large icon settings;
- 8 pt and 18 pt, Compact and Comfortable, at 100%, 150%, and 200% DPI;
- normal, hover, focus, checked, disabled, and overflow-menu states;
- centered panel arrows and exact left/right mirroring;
- the executable in title bar, taskbar, Alt+Tab, Explorer, Start/Desktop shortcuts, installed-app
  entry, Setup executable, and uninstall entry; and
- clean install/start/uninstall from the rebuilt unsigned offline installer.

Record the accepted asset revision, manifest diff, test count, screenshots, Windows/DPI/theme
matrix, installer version, and any approved exceptions in the release validation record.

## Artist handoff checklist

- [ ] One eight-frame, 32-bit `Resources/AppIcon.ico` is supplied.
- [ ] All 14 light and all 14 dark 64x64 RGBA PNGs use the exact filenames above.
- [ ] Every command PNG has a transparent background and a 6-pixel source safety edge.
- [ ] Every light/dark pair has the same non-transparent alpha footprint and optical scale.
- [ ] The right pane arrow is an exact horizontal mirror of the left pane arrow.
- [ ] Four flattened preview PNGs use the exact filenames and canvas dimensions above.
- [ ] No alternate or source files are mixed into the runtime export directory.
- [ ] Any optional wordmark, splash, About, installer-wizard, or web concepts are clearly marked
  as future concepts rather than drop-in application assets.
- [ ] Editable vector masters, palette/export notes, and symbol-intent notes are included.
- [ ] Small-size, grayscale, theme, and High Contrast review sheets are included.
- [ ] Written ownership/license and third-party-source records are included.
- [ ] All requested revisions are identified by version/date; no ambiguous `final-final` files
  remain.

The repository's asset ownership, hash gate, and current generator notes remain authoritative in
[`ASSET_PROVENANCE.md`](ASSET_PROVENANCE.md). The full application UI matrix is in
[`UI_VALIDATION_CHECKLIST.md`](UI_VALIDATION_CHECKLIST.md).
