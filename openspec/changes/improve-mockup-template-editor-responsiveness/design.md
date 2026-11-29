## Context

The focused template editor combines editable draft state with derived readiness and coverage. Static inspection found that changing the name raises readiness notifications even though the name is not a readiness input; Color selection also refreshes and replaces the sorted choices and raises derived-state notifications. Readiness policy examines Variants and source-image applicability. The coverage requirements and filtered Color choices are rendered through ordinary `ItemsControl` instances in scroll viewers, which may realize many off-screen controls. Runtime profiling is needed to confirm the relative cost of these paths.

The editor already has a coverage-loading state for explicit plan generation. This change should preserve that workflow and introduce localized pending feedback only if measured derived work remains perceptible after reducing unnecessary work.

## Goals / Non-Goals

**Goals:**

- Make template-name entry and Color applicability selection respond without waiting for unrelated derived work.
- Keep readiness and coverage feedback correct for the latest draft, including rapid successive edits.
- Keep all Color choices and coverage requirements searchable/reachable while avoiding unnecessary realization of off-screen rows.
- Measure the named interactions at the reported 419-Variant scale and verify the large-list path.

**Non-Goals:**

- Change readiness, compatibility, source-resolution, persistence, or revision rules.
- Introduce a shared application-wide background-work framework, cache, or performance benchmark project.
- Add a universal millisecond latency target without an agreed product budget.
- Change the editor's master-detail placement, draft/save semantics, or coverage-plan grouping behavior.

## Decisions

1. **Remove work that is not needed before adding asynchronous work.** Separate draft/validation notifications from readiness invalidation. A name edit updates the name and save validation but does not recalculate readiness or coverage. Reuse one readiness result for dependent presentation instead of evaluating it separately for the lifecycle label and blocker messages.

2. **Keep selection updates local and immediate.** Color checkbox state remains the direct source-image draft state. A selection change must not rebuild and sort the entire Color-choice collection unless the filter or eligible choice set changed. Readiness and coverage remain derived from the authoritative current draft.

3. **Use latest-state semantics for any remaining long calculation.** First profile the synchronous path after notification and collection work is reduced. If readiness still takes perceptible time, capture an immutable calculation input, run it away from the UI thread, and publish only if its draft generation and selected template still match. Cancel or invalidate superseded work. Show pending feedback only in the readiness/coverage area; keep unrelated editor controls available. Do not add a spinner for effectively immediate work.

4. **Virtualize the long coverage list and update Color choices incrementally.** Use an Avalonia `VirtualizingStackPanel` for coverage requirements with fixed-height rows and accessible full-text help. Keep the Color list's existing search and selected-first ordering, but move the changed choice in the collection instead of clearing and rebuilding every checkbox. Do not change coverage ordering, grouping, counts, or applicability semantics to obtain virtualization. Keep every plan requirement reachable by scrolling.

5. **Keep the user-facing contract independent of the optimization technique.** The editor must satisfy the scenarios whether improved computation makes asynchronous work unnecessary or a localized pending state is still needed. Do not disable the entire editor while derived presentation updates.

6. **No database or migration change.** All draft and persisted data shapes remain unchanged; only presentation invalidation, calculation scheduling if justified, and list realization change.

### Alternatives considered

- **Move all calculations to background tasks immediately:** rejected as the first step because it adds cancellation, stale-result, and lifetime risks while avoidable repeated calculations remain. Reconsider only after measuring the optimized path.
- **Show a whole-window spinner or disable editing during recalculation:** rejected because the name and applicability edits are the primary interaction and do not need to wait for unrelated feedback.
- **Add paging or reduce the number of displayed coverage requirements:** rejected because it would obscure complete coverage and add navigation without need; virtualization should preserve access to every requirement.
- **Add a fixed latency threshold:** deferred until a product-level response-time budget is agreed. Capture comparable before/after interaction timings and report the test environment instead.

## Risks / Trade-offs

- [Risk] Background results can arrive out of order or after the editor changes selection. → Mitigation: immutable inputs plus cancellation/generation checks; tests cover superseded calculations and selection changes.
- [Risk] Coverage-list virtualization can break keyboard navigation, automation, or row actions. → Mitigation: headless view coverage for selection, scrolling/reachability, and actions; preserve stable accessible names and current full-text help.
- [Risk] Notification splitting can leave a derived message stale. → Mitigation: enumerate readiness inputs and add focused tests that each readiness-affecting edit refreshes the result while name-only changes do not.
- [Risk] Performance varies with hardware and dataset. → Mitigation: record representative data shape and environment, compare the same actions before/after, and do not claim a universal timing guarantee.

## Migration Plan

No data migration is required. Existing saved templates, drafts, coverage plans, source-image applicability, and revision history retain their current format and meaning. If a localized loading state is added, it is transient UI state and is not persisted.

## Open Questions

None for the planned interaction contract. The need for background readiness computation remains a measured implementation choice, not a product decision.

## Implementation Plan

### Affected layers and likely files

- **App:** `src/FusionCanvas.App/Stores/CatalogSetupViewModel.cs` owns draft selection, notification fan-out, readiness presentation, and any latest-state scheduling. `src/FusionCanvas.App/Stores/MockupTemplateEditorWindow.axaml` owns the Color and coverage list presentation and localized pending indicator; code-behind changes are expected only if a chosen virtualized control needs interaction wiring.
- **Domain/Application:** preserve `MockupTemplateReadinessPolicy`, `MockupTemplateSourcePolicy`, and coverage planning as authorities unless profiling demonstrates an algorithmic hotspot that can be improved without changing results. Any such optimization belongs in the owning layer and requires equivalence tests.
- **Persistence:** no changes expected.
- **Tests:** the user requested running existing tests only, so this implementation does not add or change test files. Run the existing solution baseline and record that specific interaction timing and large-list reachability remain unverified.

### Sequence

1. Establish a repeatable baseline using a representative offering with 419 Variants and a substantial Color set. Record template-name edit response, one Color toggle response, readiness completion, and whether other editor input remains responsive. Attribute time to readiness evaluation, choice collection refresh, and visual realization where practical.
2. Split name/draft/save-validation notifications from readiness invalidation. Ensure template-name edits retain dirty tracking and save validation but do not trigger readiness work.
3. Reuse readiness output for dependent presentation and remove full Color-list reconstruction for selection-only changes. Preserve hidden selected values during search and preserve existing ordering/filter behavior.
4. Profile again. If readiness work remains perceptible, add latest-generation asynchronous computation from immutable inputs, cancellation/invalidation, localized pending feedback, and safe application of results only to the matching draft. Otherwise keep readiness synchronous and immediate.
5. Replace eager realization of large coverage lists with a compatible virtualization pattern. Preserve scrolling access, counts, requirement actions, selection behavior, and accessible full-text help. Preserve the Color-choice list's existing search, ordering, and hidden-selection behavior while updating only the selected row's order.
6. Run the existing solution test baseline only, per user instruction. Record unverified interaction and virtualization scenarios explicitly; a comparable live runtime measurement remains follow-up verification.

### Edge cases and implementation constraints

- Rapid name edits must not schedule work that readiness does not need.
- Rapid Color toggles may supersede readiness calculations; only current-state results may be displayed.
- Switching templates, closing the dialog, cancelling a draft, or changing the Offering must invalidate pending results so they cannot affect another context.
- Color search must retain selected values hidden by the query and clearing the query must restore them.
- Virtualized rows may be recycled; row commands and selection must bind to the current item, not a previous row context.
- A coverage plan can be stale, incomplete, ambiguous, or loading; list optimization must preserve those state distinctions and the exact existing plan contents.

### Verification mapping

| Acceptance scenario | Planned verification |
|---|---|
| Name edits remain available while derived work is pending | Existing solution suite plus source inspection; runtime interaction remains unverified. |
| Color selection updates readiness against the current state | Existing solution suite plus source inspection of synchronous invalidation; no new targeted test was authorized. |
| A large coverage plan stays reachable and accurate | Existing solution suite plus source inspection of virtualization; late-row scrolling and action behavior remain unverified. |
| Existing readiness and coverage behavior is unchanged | Existing domain/application tests plus solution test baseline. |
| Interaction performance improves at reported scale | Repeat the baseline runtime measurement with the same 419-Variant offering and document environment, input-response observations, derived completion, and any remaining bottleneck. No universal time threshold is introduced in this change. |

### Real-desktop coverage decision

No new Appium scenario pack is warranted for this focused maintenance change. The meaningful state and virtualization behaviors can be covered deterministically with view-model and Avalonia headless tests; a timed desktop journey would add environment-sensitive noise. One ad hoc live measurement is planned as supplemental diagnostic evidence because runtime responsiveness is the reported problem. If headless inspection reveals native-window or platform-specific virtualization risk, revisit this decision before implementation closes.
