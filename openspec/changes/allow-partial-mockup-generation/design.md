## Context

Mockup Template setup is Offering-scoped. Its readiness evaluator checks every active Variant supported by the target Design Area, and Listing's `GetEligibleTemplatesAsync` returns only globally Ready templates. `MockupGenerationService.ApplyAsync` repeats that global gate before it iterates the Item's selected Listing Colors. The loop already resolves sources and records recoverable diagnostics per Color, but partial candidates cannot reach it.

The intended behavior is contextual: retain complete Offering coverage as a useful setup/readiness signal, while determining whether a template can do useful work from the current Item's selected Colors and the target Design Area. For each requested Color, all compatible active Variants must resolve to exactly one complete source image, and those Variants must converge on the same source image, for that Color to be generated. Missing, ambiguous, or target-incompatible Colors are skipped with explanations. Other Colors proceed and persist independently, as the existing generation loop already does.

The creator does this occasional work in the Listing stage. A concise coverage summary belongs beside the template selector and Apply action; detailed repair remains in the focused Store editor. The summary updates when Item colors or template selection changes. It needs no modal confirmation: it clearly states how many selected Colors are expected to generate and identifies omissions before Apply. After Apply, actual output and diagnostic counts are shown.

## Goals / Non-Goals

**Goals:**

- Offer a partial-coverage template for generation when at least one currently selected Color can be generated safely.
- Preserve an Offering-wide `ReadyForUse` meaning: every Variant compatible with the target Design Area resolves to exactly one complete source image.
- Use the same source-resolution semantics in editor diagnostics, Listing preview, and generation.
- Show full/partial/unusable status in the context of selected Item Colors, including expected generated and skipped Colors.
- Generate each safely covered Color independently and retain successful outputs when another Color fails or is uncovered.
- Keep the Listing workflow understandable and keyboard accessible, with detailed repair in Store settings.

**Non-Goals:**

- Weakening exact-one source resolution or selecting an arbitrary source for an ambiguous Variant.
- Adding a permanent template-level Color scope or changing catalog Variant setup.
- Allowing a template with no safely generatable selected Colors to be applied.
- Changing Design artwork, Printify product variant selection, publication, or whether mockups are required for publishing.
- Introducing new persistence records, migrations, bulk assignment, or multi-Design-Area templates.

## Decisions

### 1. Keep global readiness and add request-specific generation availability

Global readiness continues to describe full Offering-wide coverage. Add a request-specific evaluation for an Offering, target Design Area, and Item selected Colors. It derives compatible active Variants for each selected Color and invokes `MockupTemplateSourcePolicy.Resolve`. A Color is covered only when it has at least one compatible Variant, every such Variant resolves to exactly one complete source, and all of those Variants resolve to the same source image. Candidate availability is:

- **Full for this Item:** every selected Color is covered.
- **Partial for this Item:** one or more but not all selected Colors are covered.
- **Unavailable for this Item:** no selected Color is covered; retain diagnostic visibility but disable Apply.

This separates reusable catalog completeness from a specific generation request without changing stored lifecycle or creating a second matching algorithm. Alternative rejected: mark a template globally Ready as soon as any Color is covered; that would make `ReadyForUse` misleading and affect other consumers.

### 2. Re-evaluate against current state before applying

The Listing summary is advisory state derived from the current Item selection. `ApplyAsync` reloads current workspace state and recalculates eligibility before creating files. Stale availability never authorizes an uncovered output. It may still proceed with any Colors that remain safely resolvable and return updated per-Color diagnostics.

Alternative rejected: trust the previously loaded template list or client summary, which could be stale after catalog/template edits.

### 3. Summarize expected outcomes in Listing without a confirmation dialog

The Listing stage shows the candidate's full-versus-partial label plus a concise `N of M selected Colors covered` summary and names/reasons for skipped Colors. The existing Apply command remains the sole explicit action. After application, show actual created outputs and skipped/failed Colors. Selection and generated outputs remain intact on recoverable failures; focus stays at or returns to the Apply/result area. No new Store editor controls are needed.

Alternative rejected: always require a modal confirmation before partial generation; the coverage summary makes consequences reviewable without adding a repetitive interruption to a recoverable local action.

### 4. Keep success and failure boundaries per Color

Continue to persist each successful output independently. Do not create an output unless each compatible Variant for that Color resolves to one unique source image, a Design PNG exists, and mapping/source input is valid. Record actionable diagnostics for missing or ambiguous source, no compatible Variant, missing Design, invalid mapping/file, and composition/persistence failures. A failure for one Color cannot roll back prior successful outputs.

Alternative rejected: make missing coverage a warning but pick one of multiple matching images, which would create nondeterministic results.

## Risks / Trade-offs

- **[Risk] Global Draft status appears to conflict with Listing availability.** → Keep the terms explicit: global coverage/readiness belongs to Store setup; Listing labels usability for the current Item and selected Colors.
- **[Risk] The Listing preview becomes stale after selection or catalog changes.** → Refresh on relevant state changes and always re-evaluate in `ApplyAsync`.
- **[Risk] A selected Color has no compatible Variant at the target Design Area.** → Count it as uncovered and explain that the template target does not support that Color.
- **[Risk] Multiple source images match one Variant.** → Treat the Color as unsafe/uncovered and explain how to refine applicability; never choose arbitrarily.
- **[Risk] Output file creation or persistence fails after earlier Colors succeeded.** → Preserve already persisted outputs, delete only a failed new file, and report actual partial results.
- **[Trade-off] A partial template may be reused without ever completing Offering-wide coverage.** → Preserve visible missing-coverage diagnostics in Store setup and Listing; do not silently promote the global lifecycle.

## Migration Plan

No data migration is required. Existing template states, source images, applicability, and revisions remain valid. Full templates continue to be fully available. Partial templates become request-available only for safely covered selected Colors. Rollback is a code rollback; stored data remains compatible.

## Open Questions

None. The user approved request-specific availability, safe per-Color partial generation, visible omissions, and retained Offering-wide readiness.

## Implementation Plan

### Domain and Application

1. Add a request-specific coverage result that captures each selected Color, compatible Variant IDs/names, resolved source IDs, status (covered, missing, ambiguous, incompatible/no compatible Variant), and a summary status (full, partial, unavailable). Keep this result framework- and persistence-independent.
2. Place the decision alongside existing mockup coverage/readiness policies. Reuse `MockupTemplateSourcePolicy.Resolve`; ensure only active target-compatible Variants and complete active source images participate.
3. Extend the Application mockup template query used by Listing to accept current Item Color identities and return all active candidate templates with their request-specific coverage plus existing global readiness diagnostics. Preserve any existing global-ready query consumers unless they are explicitly generation-related.
4. In `MockupGenerationService.LoadAsync`, use selected Listing Color IDs (with existing legacy-label compatibility where applicable) to project candidate availability and default selection. Keep no-color, invalid Item/Offering, no-template, and no-covered-color states distinct.
5. In `ApplyAsync`, reload and recompute against current selection. Permit full or partial candidates with at least one safely covered selected Color; reject unavailable candidates with their diagnostic. Retain per-Color processing, ensure ambiguity/missing/no-compatible-Variant results skip only that Color, and preserve prior successes.

### Listing UI

6. Update Listing mockup state/view model and existing template selector in `src/FusionCanvas.App` to represent Full, Partial, and Unavailable contextual status and expected counts/reasons.
7. Keep Apply enabled only for editable Items with at least one safely generatable selected Color. Present omitted Color names and reasons as ordinary text adjacent to the selector/action; preserve keyboard access and focus. Keep detailed source repair linked to Store settings.
8. After Apply, show actual successful outputs and per-Color diagnostics; do not clear existing outputs or selection on recoverable partial failure.

### Persistence and compatibility

9. Do not add schema or persistence state. Preserve globally derived template lifecycle and revision provenance. Recompute request coverage from current snapshots and current revision source images.
10. Preserve legacy listing color-label resolution where catalog IDs are unavailable; do not claim a legacy color is covered if it cannot be mapped to an active Color value and compatible Variants.

### Verification

11. Add Domain tests for full/partial/unavailable status, multiple sizes for a Color, Color with no target-compatible Variants, missing/ambiguous resolution, archived/incomplete sources, and changed current coverage.
12. Add Application tests for candidate listing, selected-color changes, global Draft but contextual partial availability, stale apply re-evaluation, fully blocked requests, mixed per-Color successes/failures, and preservation of prior outputs.
13. Add focused view-model tests for Full/Partial/Unavailable summary, Apply enabled state, diagnostics, and selection/failure preservation.
14. Add deterministic Avalonia headless coverage for the materially changed selector/status bindings and accessible coverage summary. Apply remains the existing Listing command owner, so no new focus or routed-action behavior is introduced. Do not add a desktop journey unless an existing harness can provide a material benefit beyond these deterministic tests.
15. Map each delta scenario to its focused test, run strict OpenSpec validation and `dotnet test .\FusionCanvas.sln -m:1`, and record evidence in `verification.md`.

### Acceptance-to-verification mapping

| Acceptance area | Planned evidence |
| --- | --- |
| Full/partial/unavailable request coverage and exact-one resolution | Domain policy tests |
| Selected Item Colors and current target compatibility | Domain/Application query tests |
| Current state rechecked on Apply | Application test mutating repository state between load and apply |
| Mixed generated/skipped Colors and retained outputs | Application generation tests with deterministic compositor/files |
| Listing summary, Apply state, and omission reasons | View-model tests and Avalonia headless view test |
| No-color, no-template, no-covered-color, and recoverable errors | Application/view-model tests |
| Global readiness and persistence remain unchanged | Regression tests and no-migration/schema diff review |
| Every delta scenario | Criterion evidence in `verification.md` |
