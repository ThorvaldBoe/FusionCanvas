## Why

Mockup Templates are currently offered for Listing use only when they cover every Variant compatible with their Design Area. Creators often sell or generate mockups for a subset of an Offering's many provider Colors, so otherwise useful templates are hidden even when they can produce some of the Item's selected Colors. Keep exact-one source-image safety for every output while allowing useful partial generation and explaining omissions.

## What Changes

- Separate Offering-wide template coverage from request-specific usability for the current Item's selected Colors.
- Make active templates available to Listing when at least one selected Color has compatible Variants and each of those Variants resolves to exactly one complete source image.
- Preview or clearly summarize which selected Colors will generate and which will be skipped for missing, ambiguous, or incompatible coverage before applying a partially usable template.
- Generate successful outputs independently and preserve them when other selected Colors cannot be generated; do not fabricate or arbitrarily select a source image.
- Keep full Offering coverage diagnostics and report a template as fully ready only when every compatible Variant resolves exactly once.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `mockup-template-coverage-planning`: distinguish full Offering coverage from coverage usable for a selected set of Item Colors, retaining exact-one resolution.
- `listing-mockup-generation`: expose partially usable templates for the Item, communicate per-Color outcomes, and retain independent successes.
- `listing-mockup-template-diagnostics`: present coverage-specific availability for the current Item instead of treating global Draft status as the only eligibility signal.

## Impact

This affects Domain coverage/readiness evaluation, Application template selection and mockup generation, and Listing presentation and tests. No persistence migration is expected: Item Color selections, source-image applicability, and exact-one resolution already exist. The occasional template setup flow remains in the focused Store editor; partial availability and generation feedback appear in the Listing workflow. No marketplace publishing behavior changes.

The outcome is coherent and reviewable because it changes one boundary: eligibility for mockup generation is evaluated against the current request while preserving Offering-wide diagnostics and output safety. Non-goals include changing source-image applicability, allowing ambiguous matches, introducing permanent per-template Color scopes, or requiring generated mockups for product publication.

Verification will cover coverage planning, request-specific eligibility, per-Color success and omission behavior, Listing view-model state, relevant Avalonia headless bindings/interactions, strict OpenSpec validation, and the solution test baseline.
