## Why

The Edit artwork window currently cannot render many Printify garment colors because the catalog parser drops their documented hex values. Its global color removal is also committed as soon as Apply is pressed, which prevents removing several colors in one reversible editing session, and the editor has no quick starting colors.

## What Changes

- Read display hex values from Printify catalog option-value `colors` data and show available catalog color swatches in the editor.
- Add five quick-select removal colors: black, white, dark blue, dark green, and dark red.
- Add a **Remove color** action below the tolerance explanation. Each activation stages the current color removal into the editor draft and allows another color to be selected and removed.
- Make Apply persist all staged removals and placement edits together; Cancel discards the complete draft.
- Keep the existing display-background default unchanged.

## Capabilities

### New Capabilities
- `design-artwork-color-editing`: Display catalog and quick-select colors, stage repeated global color removals, and persist or discard the draft explicitly.

### Modified Capabilities

## Impact

- Printify catalog JSON parsing and option-value metadata in `FusionCanvas.Integration` and `FusionCanvas.Application`.
- Edit artwork window, view model, service contract, and image processor in `FusionCanvas.App`, `FusionCanvas.Application`, and `FusionCanvas.Integration`.
- Focused application and Avalonia UI coverage for staged editing and color selection.

This is one cohesive Design-stage editor improvement. The user opens the existing focused editor, performs optional multiple removals and placement adjustments, then chooses Apply or Cancel. No database migration, new external service, undo-per-removal, or background-default change is included. The editor remains draft-only until Apply, and the original managed artwork remains available according to the accepted artwork editing workflow.
