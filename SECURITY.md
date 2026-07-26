# Security Policy

## Supported versions

DSTVER does not currently advertise a production-certified release. The active audit
integration branch is development software, and its export routes remain fail-closed.
When public versions exist, this section will list supported release lines and end dates.

## Reporting a vulnerability

Do not disclose a suspected vulnerability, malicious fixture, private manufacturing file,
credential, or support bundle in a public issue. Use the repository host's private security
advisory channel when available, or another private channel provided by the maintainers of
the distribution you received.

Include only the minimum data necessary:

- affected version/commit and operating system;
- reproducible steps using a synthetic or redacted file;
- impact and whether arbitrary file read/write, code execution, denial of service, or data
  disclosure is involved;
- relevant diagnostic codes/log excerpts with paths, identities, and source content redacted.

The maintainers should acknowledge receipt, reproduce privately, assess affected versions,
prepare tests/fixes, and coordinate disclosure. No response-time guarantee is made before a
maintained public release exists.

## Security boundaries

- Treat NC1, STL, STEP, settings, and support-bundle inputs as untrusted.
- Export uses explicit eligibility, bounded validation, temporary files, and atomic commit;
  bypass APIs are not manufacturing-safe.
- Diagnostic/support artifacts may contain proprietary geometry, paths, user names, and file
  content. Collect them only with consent and redact before sharing.
- Dependency advisory verification and SBOM generation are release gates, not optional notes.
