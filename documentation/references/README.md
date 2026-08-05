# Local DSTV standard reference

The DSTV standard PDF and its searchable text extraction are intentionally not redistributed in
this repository. Contributors who are authorized to use the reference should place these files
in this directory:

- `dstv_nc_eng.pdf` — normative local reference;
- `dstv_nc_eng_extract.txt` — optional search helper derived from that PDF.

The local reference used for the current implementation was retrieved on 2026-02-19 from the
Tekla-hosted DSTV standard mirror documented in [`../SOURCES.md`](../SOURCES.md). Its expected
SHA-256 is:

```text
6AFAB25DD619CC7925BBBE619C46C31D29CD25C92DF06861650CEC8C620F1761  dstv_nc_eng.pdf
```

Verify an authorized copy before using it:

```powershell
Get-FileHash -Algorithm SHA256 .\documentation\references\dstv_nc_eng.pdf
```

If the file is unavailable, do not infer a new NC1 meaning from samples or secondary websites.
Limit the change to behavior already supported by tracked contracts, or ask a maintainer to
provide the relevant standard excerpt. See [`../DSTV_SOURCE_POLICY.md`](../DSTV_SOURCE_POLICY.md).
