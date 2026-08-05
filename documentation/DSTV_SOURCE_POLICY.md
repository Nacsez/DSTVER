# DSTV/NC1 source policy

Last updated: 2026-08-05

## Authority

The authorized local `references/dstv_nc_eng.pdf` is the normative reference for DSTV/NC1
interpretation in this workspace. It is not redistributed in Git. The optional
`references/dstv_nc_eng_extract.txt` file is a search aid only. Secondary websites, sample
behavior, legacy code, and tests cannot override the standard. Acquisition and checksum
instructions are in [`references/README.md`](references/README.md).

When sources disagree, preserve the exact input, identify the relevant standard section, and
record the interpretation before changing behavior. Do not guess a manufacturing meaning to
make geometry appear plausible.

## Required process for a semantic change

1. Verify the authorized local PDF against the tracked checksum, then read the relevant standard
   text, using the extraction only to locate it.
2. Capture the block, row shape, units, face/reference-plane rules, and any flags or suffixes
   that drive the decision.
3. Check [`DSTV_MATRIX_BLOCK_CODES.md`](DSTV_MATRIX_BLOCK_CODES.md),
   [`DSTV_HEADER_26_LINE_MAP.md`](DSTV_HEADER_26_LINE_MAP.md), and
   [`DSTV_PROFILE_CODES.md`](DSTV_PROFILE_CODES.md) for the current implementation boundary.
4. Preserve raw lexemes/source spans and implement an explicit typed semantic. Unsupported or
   ambiguous meaning receives a stable source-linked diagnostic and operation-accounting record.
5. Add minimal redistribution-safe parser, semantic, geometry, and degradation tests as
   applicable. Customer/project fixtures remain local unless redistribution is approved.
6. Update the block/profile reference and `FOUNDATION.md` when the supported capability changes.

NC1 fixed-field whitespace and original bytes are meaningful. Do not trim, normalize, reflow,
or transcode fixture content. The immutable `SourceSnapshot` is the shared identity for parser,
geometry, diagnostics, processing cache, and export evidence.

## Captured marking interpretations

The following implemented interpretations are especially easy to regress:

- `SI` rows contain face/reference plane, absolute X, absolute Y, angle, text height, and text.
- Text height is expressed in millimetres and directly controls the rendered stroke height.
- X/Y are insertion coordinates on the selected face plane; they are not a request to center the
  final word around that coordinate.
- The angle uses mathematical positive rotation in the selected plane.
- Numeric suffix annotations such as `5.00s` retain their lexeme while exposing the numeric
  prefix for typed use.
- Standard `r` and `z` flags are preserved even when a downstream renderer does not yet apply
  them.
- `KO` and `PU` are contour-defined geometry markings, not text rows.
- Plane-scoped `S0`–`S9`, `K0`–`K9`, and `P0`–`P9` use the active `E0`–`E9` reference plane and
  omit a face token from row data.
- Text is read from the outward material side. Handedness correction may reflect glyph advance
  inside the existing face-local bounds, but it must not change the selected face, insertion
  location, angle, vertical direction, or world-space footprint.

New interpretations belong in the relevant code-backed reference document and tests rather
than only in a work log or chat transcript.
