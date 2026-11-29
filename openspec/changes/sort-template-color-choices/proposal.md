## Why

Creators configure supported colors in the Mockup Template editor, but the selector currently follows catalog order that can appear arbitrary. A predictable list makes colors easy to locate while keeping configured colors visible.

## What Changes

- Order selected template colors before unselected colors.
- Order each group alphabetically by the visible color label, independent of source catalog order.
- Keep the ordering current as selections and search text change.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `product-supplier-setup`: add a requirement for the order of colors in the focused Mockup Template editor's color selector.

## Impact

The behavior is owned by `CatalogSetupViewModel` and its existing color-choice collection in the App layer. No data, persistence, API, or dependency changes are required. Verification can cover the ordering in focused view-model tests; the visible interaction and layout do not change.
