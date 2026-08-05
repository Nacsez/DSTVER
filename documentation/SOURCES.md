# Research Sources

Last updated: 2026-08-05.

## Canonical NC1 source of truth (authoritative)

1. Official DSTV standard, retained only as an authorized local reference:
`documentation/references/dstv_nc_eng.pdf`
- Upstream mirror used for retrieval:
`https://support.tekla.com/dist/sxf/document/dstv_nc_eng.pdf`
- Local mirror retrieval date: `2026-02-19`.
- Expected SHA-256:
  `6AFAB25DD619CC7925BBBE619C46C31D29CD25C92DF06861650CEC8C620F1761`.
- The PDF is not redistributed in Git. Setup and verification instructions are in
  `documentation/references/README.md`.

2. Search helper derived from the standard:
`documentation/references/dstv_nc_eng_extract.txt`
- Use for text search only. If extract text and PDF disagree, the PDF wins.

## Supporting external references (informational)

1. NEM 2006 DSTV interface standard PDF:
`http://www.steel.org.lv/files/DSTV-Interface-Standard.pdf`

2. SDS2 NC1 helper documentation (block tables and examples):
`https://techsupport.sds2.com/sds2_2023/Topics/nc1_hlpr.htm`

3. FICEP CNC interface notes (profile and block code references):
`https://ficepgroup.com/cnc-interface/`

4. Tekla Structures DSTV file description:
`https://support.tekla.com/doc/tekla-structures/2024/int_dstv_file_description`

5. Tekla Structures profile type mapping:
`https://support.tekla.com/doc/tekla-structures/2024/int_profile_type`

## Internal repository references used

1. Parser block handling:
`Core/Parsing/DstvPartParser.cs`

2. Header field mapping and numeric parsing behavior:
`Core/Parsing/TextParser.cs` (`Headerizer`)

3. Generic matrix extraction and numeric-annotation parsing:
`Core/Parsing/TextParser.cs`

4. Face token mapping:
`Core/Domain/DstvModel.cs`

5. Feature geometry behavior and warnings:
`Core/Geometry/DstvGeometryBuilder.cs`

6. Profile rendering switch:
`Core/Rendering/ProfileRender.cs`

7. Test contracts:
`tests/DSTVER.Tests/` contains source/parser/semantic, topology/geometry, presentation,
processing/cache, responsive UI, Help, export-safety, and package-layout suites. The categorized
map is in `documentation/FOUNDATION.md`.

8. Local sample inventory:
`testdata/dstv-samples`
