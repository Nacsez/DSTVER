## Outcome

<!-- What user-visible or contributor-visible result does this change produce? -->

## Scope and protected contracts

<!-- Name affected subsystems and the DESIGN_CONTRACT/ADR behaviors that must not regress. -->

- [ ] I reviewed `AGENTS.md` and `documentation/DESIGN_CONTRACT.md`.
- [ ] I treated stale branches, dated audits, and older screenshots as evidence rather than current direction.
- [ ] UI changes are incremental; no protected surface was replaced wholesale without an explicit contract decision.
- [ ] I kept unrelated work and generated/private artifacts out of this change.
- [ ] Any DSTV/NC1 interpretation follows `documentation/DSTV_SOURCE_POLICY.md`.

## Validation evidence

<!-- Include exact commands, configuration/filter, test counts, SDK, duration, and artifact path. -->

- [ ] Focused regression tests pass.
- [ ] The redistributable/full applicable suite passes.
- [ ] Warning-as-error build and startup smoke pass.
- [ ] Applicable manual UI/consumer/package checks are recorded below.

Manual checks or reason not applicable:

## Documentation and compatibility

- [ ] Installed Help is updated for visible workflow/label changes, or is not affected.
- [ ] Design/architecture/validation documentation is updated, or is not affected.
- [ ] Settings, cache identity, file formats, diagnostics, and migration effects are described.
- [ ] `CHANGELOG.md` is updated for a user- or contributor-visible change.

## Remaining risk

<!-- List unresolved risks and follow-ups. Write “None known” only after reviewing the diff. -->
