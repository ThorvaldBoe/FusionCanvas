## Context

The Design workspace currently exposes global color removal in a focused window. Final-artwork placement already has separate application contracts and an Avalonia surface for transparency-based bounds detection, movement, scaling, and rendering. The requested Edit window brings these operations together. The shared editor must combine both draft values before it writes output, while keeping original assets and managed files recoverable.

The primary workflow is occasional image cleanup and composition. The compact Design slot action opens a focused editor so the main workspace keeps its current footprint. The initial image state shows the full canvas, detected blue bounds, and color controls; an all-transparent image reports why bounds editing and Apply are unavailable. Changed edits remain drafts until Apply; Cancel or confirmed dismissal discards them. The invoking action regains focus after close. The existing global-removal warning, tolerance preview, and no-match/all-pixels-removed safeguards remain in effect.

## Goals / Non-Goals

**Goals:**

- Rename the entry button and editor to Edit.
- Reuse minimum nontransparent bounds detection and pointer/keyboard bounds editing, with a blue rectangle.
- Apply color removal and bounds transformation together into one PNG and update the selected Design slot.
- Preserve original asset records/files and clean staged output after failures.
- Preview the transparent artwork over a custom RGB color or one of the Item's selected Listing Colors, without changing image data.
- Keep empty, read-only, busy, error, cancellation, and unsaved-draft states clear and testable.

**Non-Goals:**

- New editing operations beyond existing global color removal and bounds move/scale.
- Non-proportional resizing, crop-to-content, arbitrary rotation, brush edits, or AI processing.
- Changing the standalone preview and its existing adjustment behavior outside the new Edit entry flow.
- Displaying every color in the Offering catalog; only colors currently selected for this Item's Listing appear as tiles.
- Adding persistence schema, packages, or external services.

## Decisions

### Use one Edit view model and one draft

Extend the focused color-removal window to coordinate source bitmap, color-removal preview, and bounds draft. Reuse `IArtworkImageProcessor.InspectAsync` for initial bounds and `ArtworkAdjustmentSurface` for pointer and keyboard geometry interactions. The rectangle uses a blue accent distinct from the existing color-removal overlay. Keep source pixel dimensions as the coordinate system; the surface converts pointer movement and resize geometry to `ArtworkPixelRectangle` values. Preserve aspect ratio and existing opposite-corner anchoring. Bounds may extend beyond the canvas while drafting; rendering clips the final image naturally.

Alternative: keep color removal and adjustment in separate windows. This leaves the same image's two edits impossible to apply together and repeats source selection, so it does not satisfy the requested one-session workflow.

### Compose processing before persistence

The application service computes the color-removal raster in memory when a color has been selected, otherwise starts from original PNG bytes. It then transforms the resulting raster from its detected visible bounds to the draft target bounds. When no placement edit was made, use the existing bounds so color-only output is not rescaled. When only placement changed, transform the original image. Persist exactly one output via the existing managed file store and workspace repository, updating the slot assignment atomically with the asset/link addition. Preserve the original asset/link/file unchanged. Reject no-match or all-visible-pixels-removed color selections as today.

Keep orchestration in Application and ImageSharp decoding, removal, and transform operations in Integration behind existing ports. Prefer composing existing processor operations over moving pixel logic into the App. If a narrow in-memory color-removal result API is needed, add it to the existing application-facing service/processor contract and keep the UI unaware of raster internals.

Alternative: call the existing color-removal Apply and then artwork adjustment Apply. That creates two persisted outputs and can leave the slot pointing to an intermediate result if the second operation fails. One combined render and workspace save avoids partial success.

### Retain explicit Apply and confirm only on dismissal

Apply is explicit and creates one resulting managed image, so no additional destructive confirmation is needed; the source remains available. If a changed draft is dismissed, ask before discarding it. Keep Cancel immediate and restore focus to the invoking Edit action. Preview refreshes use cancellation/generation guards so stale color previews do not overwrite current settings.

### Keep display background separate from artwork edits

Render the background color below the transparent image in the preview canvas. RGB sliders and selected Listing Color tiles update only this presentation layer; they do not enter the image processor request, do not mark the image draft dirty, and do not enable Apply by themselves. Build the tile list in Application from resolved Listing Color selections, filtered to active Color option values on the currently configured Offering. Preserve selection order and names even when approximate `hex` metadata is missing or malformed; disable those tiles and explain the unavailable display RGB value in their tooltip. The App accepts only a valid catalog hex or integer RGB component values.

### Verification strategy

Cover pixel order and bounds transforms with existing processor tests plus focused fixtures proving color removal happens before transform, output dimensions remain stable, and transparent uncovered regions remain transparent. Application tests verify one output/link/slot update, original preservation, and rollback cleanup. Add Avalonia headless tests for window construction, blue bounds visibility, pointer move/resize and keyboard interaction, color selection/tolerance, combined Apply, dismissal confirmation, and focus. No Appium journey is warranted: the workflow has no native OS integration and its material input and persistence seams are deterministic under headless tests.

## Risks / Trade-offs

- **[Risk]** Combining color removal and resizing can yield unexpected antialiasing at transformed edges. **Mitigation:** use the existing deterministic ImageSharp resize path and preview the exact resulting composition before Apply where practical.
- **[Risk]** A user can move artwork fully outside the canvas. **Mitigation:** preserve the full-resolution original and show the clipped result preview; Apply remains available only when some visible pixels remain.
- **[Risk]** Existing image-edit persistence paths have different lineage semantics. **Mitigation:** use one application transaction modeled on global color removal: retain the source asset and file, add one derived asset, and update the slot assignment in the same snapshot save.
- **[Risk]** Pointer coordinates can drift when the image is letterboxed or the window resized. **Mitigation:** reuse the shared adjustment surface's canvas-to-image mapping and test non-square images in the headless view harness.

## Migration Plan

No database migration is required. Existing slot assignments and files remain readable. The new Edit result uses the same managed asset/link structures and updates only the selected slot assignment. Rollback is a code rollback; already-created outputs remain ordinary managed image assets and the original source is unchanged.

## Open Questions

None. The combined Apply behavior, source preservation, and one-result persistence are resolved.

## Implementation Plan

1. **Application contracts and orchestration**
   - Extend the existing global color-removal service contract/result to accept optional `ArtworkPixelRectangle` target bounds and support placement-only edits.
   - Add a narrow processor path to calculate a transparent image in memory and then transform its visible bounds; do not persist intermediate files.
   - Update `GlobalColorRemovalService` (or extract a cohesive Design image edit application service if needed to keep responsibility focused) so validation, editability, source resolution, derived `Asset`/`AssetLink`, `DesignSlotAssignment` replacement, content-risk bookkeeping, and cleanup occur once.
   - Leave Domain independent of image libraries and keep ImageSharp work in Integration.

2. **Integration processing**
   - Extend the existing global color processor and `ImageSharpArtworkImageProcessor` composition so a color-removed PNG can be transformed to target bounds without a second persistence cycle.
   - Preserve canvas width/height, alpha semantics, maximum decoded pixels/encoded size, and cancellation checks.
   - Add processor tests for color-only, placement-only, combined operation ordering, clipping, unchanged canvas size, and all-visible removal.

3. **App editor and entry point**
   - Rename Design slot labels and accessible names from “Remove color” to “Edit”; rename the focused window title and explanatory heading.
   - Extend `GlobalColorRemovalViewModel` to load inspection bounds, track draft target bounds and dirty state, compose preview display, and compute `CanApply` for color-only, placement-only, or combined edits.
   - Embed/reuse `ArtworkAdjustmentSurface` in `GlobalColorRemovalWindow`; update its outline to blue while preserving checkerboard, color overlay, and image aspect ratio.
   - Wire focus, cancellation, close confirmation, error, and successful slot selection through the existing Design stage/window coordinator.
   - Add a preview-only backdrop layer with 0–255 RGB controls and named swatches from selected Listing Colors, including graceful disabled tiles for missing or invalid RGB metadata.

4. **Tests and gates**
   - Add Application service tests for single-result persistence, source preservation, assignment update, invalid/read-only/no-visible states, and output cleanup after repository failure.
   - Add view-model and Avalonia headless tests for initialization, movement/resizing, color selection, combined Apply, Cancel, dismissal confirmation, focus, and failure recovery.
   - Run focused processor, Application, and App test projects, strict OpenSpec validation, then `dotnet test .\\FusionCanvas.sln -m:1`.
   - Record each scenario's evidence, changed-scope review, and baseline result in `verification.md` before archiving.

## Acceptance-to-Verification Mapping

| Acceptance scenario | Planned verification |
| --- | --- |
| Edit entry and read-only state | App view-model tests and Avalonia headless control-state test |
| Transparent/opaque/empty bounds and blue outline | Image processor bounds tests and headless surface test |
| Move and proportional resize, including off-canvas draft | Geometry tests and routed pointer/key headless tests |
| Color-only, placement-only, and combined Apply | Integration pixel tests plus Application orchestration tests |
| Cancel and confirmed discard | View-model and headless dismissal-flow tests |
| Persistence failure preserves original and slot | Application tests with failing repository/output store |
| Keyboard access, focus return, busy/errors | Avalonia headless tests |
| No Appium journey | Not applicable: no native/OS seam; covered by deterministic headless interaction and Application tests |
