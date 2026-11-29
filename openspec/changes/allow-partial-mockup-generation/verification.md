# Verification

## Acceptance evidence

| Acceptance criteria | Result | Evidence |
| --- | --- | --- |
| Offering-wide readiness remains distinct from request-specific full, partial, and unavailable coverage; each Color needs compatible Variants, exact-one resolution, and one common source image | PASS | `MockupTemplateGenerationCoveragePolicyTests` covers all-size convergence, partial Colors, missing/ambiguous sources, and no target-compatible Variants. Existing `MockupTemplateReadinessPolicy` remains unchanged. |
| A globally Draft Template can be used when it covers one or more selected Item Colors; uncovered selected Colors are identified | PASS | `LocalMockupTemplateReadinessTests.ListingOffersGloballyDraftTemplateForCoveredSelectedColorAndSkipsUncoveredColor`; `StageToolViewModelsTests.ListingTool_OffersPartiallyCoveredTemplateAndShowsSkippedColorsBeforeApply`. |
| No safely covered selected Colors prevent generation and return current per-Color diagnostics | PASS | Existing ambiguity rejection in `MockupGenerationApplicabilityRegressionTests`; Domain coverage tests for missing and ambiguous resolution; Application generation query filters unavailable Templates. |
| Current state is re-evaluated before Apply; stale coverage cannot create an output | PASS | `LocalMockupTemplateReadinessTests.ApplyRechecksCoverageAfterTheListingSummaryWasLoaded`; asserts no output is saved after source coverage is removed between load and apply. |
| Partial generation creates independent successful outputs and skips missing, ambiguous, or incompatible selected Colors without arbitrary source selection | PASS | `LocalMockupTemplateReadinessTests.ListingOffersGloballyDraftTemplateForCoveredSelectedColorAndSkipsUncoveredColor`; `MockupGenerationApplicabilityRegressionTests.Apply_reports_ambiguity_when_each_size_has_a_different_source_for_one_color`. Existing per-Color design/file/mapping failure handling is preserved. |
| Listing distinguishes partial request coverage from global Offering completeness, shows omissions before Apply, and retains output/result feedback | PASS | `StageToolViewModelsTests.ListingTool_OffersPartiallyCoveredTemplateAndShowsSkippedColorsBeforeApply`; `MainWindowConstructionTests.ListingShowsSelectedTemplateCoverageAndUncoveredColorGuidance`; existing Listing output-preservation tests. |
| No Offering, no Colors/Templates, protected Item, recoverable diagnostics, and no-covered-Color states remain distinct | PASS | Existing `StageToolViewModelsTests` blocked, protected, and error cases plus Listing generation regression tests. |
| Persistence schema and Template revision behavior remain unchanged | PASS | No schema, repository mapping, or migration changes. Output provenance continues to use the current saved Template revision. |

## Validation commands

- `openspec validate allow-partial-mockup-generation --strict --json` — PASS, no issues.
- `openspec validate --all --strict --json` — PASS, 103/103 specs and changes valid.
- `git diff --check` — PASS.
- `dotnet test .\FusionCanvas.sln -m:1` — PASS; Domain 306, Application 745, Integration 476, App 1,066, UiDescription 29; 2,622 total, 0 failed, 0 skipped.

## Limitations

- NuGet emitted `NU1900` warnings because the vulnerability-data feed at `api.nuget.org` was unreachable. Package restore and all test projects completed successfully.
- No live desktop run was needed; the modified selector and coverage text are covered by deterministic Avalonia headless tests.
