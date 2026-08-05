# DSTVER Asset Provenance and Regression Gate

Last reviewed: 2026-08-03

## Project-owned visual assets

The application icon, light/dark command PNGs, and preview images under
`Resources/BrandIcons` are DSTVER project assets maintained by the project authors. They were
generated for DSTVER with the project-local icon-builder workflow and are distributed with the
application under Apache-2.0. The application does not embed the Microsoft Fluent UI System
Icon SVG subset previously used by the modernized command surface.

The runtime set contains 12 command images in both light and dark variants. Every runtime image
is a 64x64 PNG so the application can downsample cleanly for font-relative Small and Large
display modes. Preview images remain at their reviewed 256x256 and 798x606 dimensions.

The renderer crops transparent canvas margins in memory before scaling so the visible artwork,
not the original 64x64 file boundary, tracks the requested text-relative size. Source PNG bytes
remain unchanged. `reload-reprocess` uses the reviewed `reset-view` refresh artwork as an explicit
fallback until a dedicated project-owned PNG pair is approved. Normal, hover, disabled, and
toggled button states retain the same command image; state is communicated through styling.

## Change process

`Resources/BrandIcons/ASSET_MANIFEST.sha256` pins the reviewed bytes for all 28 PNG files.
`BrandIconAssetTests` verifies:

- every manifest entry exists and no unreviewed PNG is added silently;
- every SHA-256 digest matches;
- light/dark runtime assets remain 64x64; and
- preview dimensions remain unchanged.

An intentional visual update must replace both theme variants where applicable, review the
result at supported DPI/font settings, regenerate the manifest, and record the reason in the
changelog. Changing only the renderer or substituting another icon source does not authorize
overwriting these reviewed assets.
