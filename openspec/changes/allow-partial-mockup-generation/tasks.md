## 1. Domain request coverage

- [x] 1.1 Add a domain result/policy for full, partial, and unavailable coverage against selected Item Colors and a target Design Area, reusing exact-one source resolution.
- [x] 1.2 Add domain tests for multi-size Color coverage, missing/ambiguous sources, no compatible target Variants, and active/archive/incomplete source conditions.

## 2. Application eligibility and generation

- [x] 2.1 Extend the Listing-facing template query to return all active templates with global readiness and request-specific coverage for the Item's current selected Colors.
- [x] 2.2 Update generation loading to project current contextual availability and useful no-color/no-template/no-covered-color diagnostics, including supported legacy color resolution.
- [x] 2.3 Update Apply to recompute current coverage, allow full or partial requests with at least one covered Color, and retain per-Color success while reporting missing, ambiguous, incompatible, design, file, mapping, and persistence failures.
- [x] 2.4 Add Application tests for contextual availability, Draft-but-partially-usable templates, stale state between load and apply, all-uncovered rejection, mixed success/failure, and preservation of existing outputs.

## 3. Listing presentation

- [x] 3.1 Update Listing mockup view-model state to distinguish full, partial, and unavailable templates and show expected covered/uncovered selected Colors.
- [x] 3.2 Update the Listing template selector and Apply/result area to show contextual coverage before Apply and actual per-Color results afterward, retaining selection, outputs, keyboard access, and focus through recoverable outcomes.
- [x] 3.3 Add focused view-model tests and an Avalonia headless test for status bindings, Apply enabled state, omission diagnostics, and accessible coverage text.

## 4. Acceptance verification and delivery

- [x] 4.1 Review all changed OpenSpec scenarios against implementation and tests; add or update `verification.md` with criterion-level method, result, evidence, and limitations.
- [x] 4.2 Run strict OpenSpec validation and address any artifact or implementation drift.
- [x] 4.3 Run `dotnet test .\FusionCanvas.sln -m:1` and resolve failures in the scoped change.
