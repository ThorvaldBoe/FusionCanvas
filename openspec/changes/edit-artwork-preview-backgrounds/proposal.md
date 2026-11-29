## Why

The Edit artwork window can preview transparency over a temporary color, but the color is not explicitly switchable off and its swatches appear only after Listing Colors are selected. Background inspection is useful earlier in Design, so it should expose the configured Offering's catalog colors without requiring later Listing setup.

## What Changes

- Add an enabled/disabled control for the preview background; disabled displays the artwork over the transparent checkerboard.
- Populate preview swatches from all active Color values in the Item's configured Offering, whether or not they are selected for its Listing.
- Keep background settings presentation-only and preserve their current default enabled state.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `design-image-editing`: update the preview background controls and source of catalog color swatches.

## Impact

The Design stage state builder, Edit artwork view model and window, focused Application/App tests, and the `design-image-editing` delta spec are affected. No persistence, image-processing, or database changes are needed. The feature remains in the focused Edit window and its controls do not alter saved artwork.
