## Context

The Edit artwork view model already owns a preview-only background color and the App draws it below transparent artwork. Design stage state currently filters swatches to `ListingColorSelections`, which may be empty before the Listing stage. The accepted `design-image-editing` behavior must be amended because it currently requires selected Listing Colors.

## Decisions

- Keep the control inside the Edit window's existing “Display background” expander.
- Add a checked-by-default “Show background” checkbox. Turning it off removes the backdrop layer, revealing the checkerboard; it does not clear the last RGB choice. Re-enabling restores that choice. Disable the RGB and swatch controls while off.
- Populate tiles from all non-archived `OptionKind.Color` values for the Item's active configured Offering, in catalog sort order. Do not include colors from other Offerings or require Listing Color selection.
- Keep missing/invalid approximate RGB tiles visible and disabled, preserving the existing tooltip behavior.
- Keep backdrop enablement and color display-only: neither enters edit persistence, marks the artwork draft dirty, nor enables Apply.
- No Appium journey: this focused, local presentation state is covered by the view model and Avalonia headless window tests; the catalog selection decision is covered at Application level.

## Risks and trade-offs

- An Offering may have many colors. Retain the existing wrapped, scrollable swatch area so the controls do not grow the editor without bound.
- The Offering can be absent or have no Color values. Show a concise empty-state message and preserve the custom RGB controls when the backdrop is enabled.

## Migration

No data migration or persisted state changes are required.

## Implementation Plan

1. **Application** — Update `DesignStageService.BuildListingPreviewColors` (and state naming only if useful) to return every active Color value from the Item's active configured Offering in catalog order; preserve approximate RGB parsing and missing metadata. Update `DesignStageServiceTests` to prove unselected catalog values appear and archived/non-Color/other-Offering values do not.
2. **App view model and view** — Add a default-enabled background toggle to `GlobalColorRemovalViewModel`; make `PreviewBackgroundColor` null while disabled while retaining the last selected RGB; notify bound properties on toggle. Add a checkbox and disable the RGB/slash swatch controls while off. Replace the Listing-selection empty state with a catalog empty state.
3. **Verification** — Add view-model assertions for disable/re-enable, retained color, and unchanged dirty/Apply state, plus headless assertions for rendered toggle and bound control state. Run focused Application/App tests, strict OpenSpec validation, and the solution test baseline. Record criterion-level evidence in `verification.md`.

## Acceptance-to-Verification Mapping

| Acceptance scenario | Planned verification |
| --- | --- |
| Disable and re-enable background while preserving color and draft state | View-model and Avalonia headless tests |
| Preview an unselected catalog Color, sorted and scoped to the active Offering | `DesignStageServiceTests` |
| Invalid RGB metadata remains visible and unavailable | Existing/updated Application and App tests |
| Custom RGB changes the enabled backdrop only | Existing view-model test plus toggle-state test |
| No active Offering/Color values gives a clear empty state | Application state test and headless view assertion |
| Appium journey | Not applicable; no native OS seam, and focused deterministic layers cover the behavior |
