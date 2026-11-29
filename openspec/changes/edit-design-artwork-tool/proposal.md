## Why

The Design workspace exposes a narrowly named color-removal action even though creators need a focused place to make several practical edits to final artwork. A unified Edit surface will retain color removal and add direct control over the artwork's placement and scale on its transparent canvas.

## What Changes

- Rename the Design-stage “Remove color” action and its focused window to “Edit.”
- Add an automatically detected, blue outline around all nontransparent artwork pixels, with pointer controls to move and proportionally resize it.
- Allow color removal and artwork placement changes in the same editing session; one Apply writes one combined result while preserving the original asset.
- Add a temporary display background control with custom RGB selection and compact tiles for the colors selected for this Item's Listing, with each tile's name shown on hover. Colors offered by the Offering but not selected for this Item's Listing are not shown.
- Keep image dimensions and the existing color-removal controls and safeguards.

This is one cohesive module because color, placement, and backdrop controls all help inspect and edit the same selected Design image in one focused surface. Backdrop changes remain preview-only; color and placement share one Apply and Cancel lifecycle. It does not add unrelated image-editing tools.

## Capabilities

### New Capabilities

- `design-image-editing`: defines the unified Design-stage Edit surface, combined color-removal and artwork-placement workflow, and temporary display background preview.

### Modified Capabilities

- `design-artwork-adjustment`: specify the blue editable bounds rectangle and its inclusion in the unified Edit workflow.

## Impact

- **App:** Design-stage action labels, focused editor view model and window, image preview interaction, and edit-state coordination.
- **Application:** coordinate color-removal processing with existing artwork inspection/transformation and persist one resulting managed image.
- **Integration:** reuse existing ImageSharp bounds detection, rendering, and color-removal processors.
- **Verification:** update application tests for combined processing and add headless Avalonia coverage for bounds display, pointer move/resize, and combined Apply/Cancel behavior.
- No new package or database schema is required. The original image remains available, and existing source-preservation and persistence-cleanup behavior continues to apply.
