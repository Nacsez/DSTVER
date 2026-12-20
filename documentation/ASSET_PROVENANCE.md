# DSTVER Asset Provenance and Regression Gate

Last reviewed: 2026-12-19

## Public documentation images

The [overview](../README.md), [feature gallery](FEATURES.md) and release notes use six
illustrations and 16 spotlight cards from the DSTVER 1.0.0 press pack. The PNGs in `documentation/media/`
show synthetic demonstration parts. The exchange comparison shows the exported files opened
and coloured in FreeCAD. It illustrates file exchange without requiring a plug-in.

Keep these reviewed images separate from the runtime artwork. Use repository-relative paths
so a checkout can display them without access to draft release assets. Before replacing them,
check the source rows, paths, titles and metadata for private information, then verify the
rendered pages on GitHub. Customer files, raw test captures and logs stay outside the repository.

## Project-owned visual assets

The application icon, light/dark command PNGs, and preview images under
`Resources/BrandIcons` are DSTVER project assets maintained by the project authors. They were
generated for DSTVER with the project-local icon-builder workflow and are distributed with the
application under Apache-2.0. The application does not embed the Microsoft Fluent UI System
Icon SVG subset previously used by the modernized command surface.

The runtime set contains 14 command images in both light and dark variants. Every runtime image
is a 64x64 PNG so the application can downsample cleanly for font-relative Small and Large
display modes. Preview images remain at their reviewed 256x256 and 798x606 dimensions. The
mirrored Workspace Parts and inspector panel arrows are generated deterministically by
`tools/assets/Build-PanelToggleIcons.ps1`; their light/dark outputs are reviewed and pinned just
like the other runtime artwork.

Regenerate only that reviewed arrow pair from the repository root with:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass `
  -File .\tools\assets\Build-PanelToggleIcons.ps1
```

The renderer crops transparent canvas margins in memory before scaling so the visible artwork,
not the original 64x64 file boundary, tracks the requested text-relative size. Source PNG bytes
remain unchanged. `reload-reprocess` uses the reviewed `reset-view` refresh artwork as an explicit
fallback until a dedicated project-owned PNG pair is approved. Normal, hover, disabled, and
toggled button states retain the same command image; state is communicated through styling.
The compact panel utilities are the deliberate exception to the global None setting: their
mirrored arrows remain the visible symbols in None/Small/Large, with None using the Small
text-relative size. They never fall back to visible L/R captions, and retain the full accessible
command name and tooltip in every mode.

## Change process

`Resources/BrandIcons/ASSET_MANIFEST.sha256` pins the reviewed bytes for all 32 PNG files.
`BrandIconAssetTests` verifies:

- every manifest entry exists and no unreviewed PNG is added silently;
- every SHA-256 digest matches;
- light/dark runtime assets remain 64x64; and
- preview dimensions remain unchanged.

An intentional visual update must replace both theme variants where applicable, review the
result at supported DPI/font settings, regenerate the manifest, and record the reason in the
changelog. Rebuild the panel-arrow pair with the checked-in script rather than hand-editing its
PNG outputs. Changing only the renderer or substituting another icon source does not authorize
overwriting these reviewed assets.

## External artist handoff

The exact 33-file drop-in inventory, Windows ICO frame table, runtime PNG export contract,
light/dark pairing, visible-content safety edge, accessibility review, editable-source package,
licensing record, and acceptance checklist are in
[`ICON_ARTIST_HANDOFF.md`](ICON_ARTIST_HANDOFF.md). Give that sheet to an external artist before
work begins.

Keep artist masters and alternate concepts outside `Resources/BrandIcons`: the project publishes
every file under that directory. Replace reviewed exports only after visual approval, then update
the 32-entry PNG manifest and regression evidence. `AppIcon.ico` is compiled into the application
and installer but is not part of the PNG manifest.
