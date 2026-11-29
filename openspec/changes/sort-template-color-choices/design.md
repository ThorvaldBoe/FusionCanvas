## Context

The focused Mockup Template editor presents color option values in an `ItemsControl` bound to `FilteredTemplateColorChoices`. `CatalogSetupViewModel.RebuildChoices` currently preserves the incoming catalog order, and filtering preserves that same order. Catalog order is not a useful discovery order for this selector.

## Goals / Non-Goals

**Goals:**
- Present selected colors first and alphabetically sort both selected and remaining colors by their visible labels.
- Apply the same order to search results and refresh it as selection changes.
- Keep catalog and persistence ordering untouched.

**Non-Goals:**
- Change color eligibility, selection semantics, search matching, or persisted template color order.
- Change any other option-value selector.
- Add real-desktop UI automation; this small ordering rule is deterministically observable at the view-model boundary.

## Decisions

- Sort only the derived `FilteredTemplateColorChoices` presentation collection. Keep `TemplateColorChoices` in its existing catalog-derived order so unrelated selection serialization and catalog behavior do not change.
- Order by `IsSelected` descending, then `Label` using `StringComparer.OrdinalIgnoreCase`. Labels are the text users see, and case-insensitive ordering provides natural alphabetical scanning.
- Recompute the presentation collection after a template color selection changes and after search text changes. Filtering happens before ordering, so results remain selected-first and alphabetical.

## Risks / Trade-offs

- [Labels include the option name as well as the color value] → All choices in this selector are Color values; sorting the visible label directly matches the requested alphabetical list and avoids introducing a second label parser.

## Migration Plan

No data migration or compatibility change is needed. The order is presentation-only.

## Open Questions

None.

## Implementation Plan

1. Update `CatalogSetupViewModel.RefreshFilteredTemplateColorChoices` to filter choices, then sort selected choices first and alphabetically by `Label` with `StringComparer.OrdinalIgnoreCase` before replacing the filtered collection.
2. Invoke that refresh when `ChoiceSelectionChanged` receives an `IsSelected` property change for a member of `TemplateColorChoices`; preserve existing refresh and command notifications.
3. Update the focused selector ordering coverage in `tests/FusionCanvas.App.Tests/CatalogSetupViewModelTests.cs` if implementation verification is requested. No view markup changes are expected because the view already binds to the filtered collection.

## Verification Mapping

| Scenario | Verification |
| --- | --- |
| No selection | View-model assertion that all visible choices are alphabetized |
| Selected colors | View-model assertion that selected choices are first, then remaining choices, each alphabetized |
| Selection changes | View-model assertion that visible ordering refreshes immediately after toggling selection |
| Search | View-model assertion that results preserve selected-first alphabetical order and hidden selection remains intact |

Strict OpenSpec validation is also required. Real-desktop Appium coverage is not warranted: the change is deterministic list ordering in view-model presentation state, with no new UI control or framework interaction.
