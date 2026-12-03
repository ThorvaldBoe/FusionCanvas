## Context

The focused Edit artwork window already supports RGB background sliders and Printify catalog background swatches. `PrintifyCatalogClient` currently reads only `hex`/`hex_color`, while the documented catalog shape also supplies a `colors` array; imported option-value metadata therefore loses display color for values such as Sport Gray. The window also has one selected removal preview, and Apply passes only that one removal to the application service. Its selected background starts white with the background enabled.

The primary workflow is occasional per-image editing in the existing focused editor. The requested quick-select colors belong with the preview background controls, between the RGB sliders and catalog swatches. Color removal remains an explicit, separate action after the tolerance and explanatory text. No change to the existing white/enabled background default is in scope.

## Goals / Non-Goals

**Goals:**

- Preserve a valid display hex from Printify's catalog color data and show it in the catalog swatch list.
- Add five fixed display-background swatches: black `#000000`, white `#FFFFFF`, dark blue `#1E3A8A`, dark green `#166534`, and dark red `#991B1B`.
- Stage multiple global removals against the progressively updated draft image.
- Persist cumulative removal and placement edits only on Apply; discard them on Cancel; preserve the draft on persistence failure.
- Keep color selection, tolerance, preview, keyboard focus, busy state, and errors understandable in the focused editor.

**Non-Goals:**

- Change the display-background visibility or default selection.
- Add per-removal undo, local/flood selection, feathering, or any new matching algorithm.
- Change the existing source/related-image preservation policy or add a database migration.
- Add a real-desktop Appium journey; the material interactions are deterministic and covered by the headless UI harness and lower-layer tests.

## Decisions

### Use the catalog's actual hex data

Parse a valid entry from `colors` when the option-value object does not provide a usable legacy `hex` or `hex_color`. Preserve legacy field support. Store the selected valid value in the existing option-value metadata `hex` field, which already feeds `DesignPreviewColorOption`. Do not infer a color from a name such as “Sport Gray”: names can be ambiguous and a guessed value would misrepresent a physical product color. If an array has multiple entries, use its first valid hex as the representative preview color; retain the existing unavailable state if none is valid.

### Keep quick colors as preview-background choices

Place five fixed swatches in the existing Display background expander between RGB sliders and catalog colors. Use the same background-selection method as the catalog swatches so RGB values and the displayed hex stay synchronized. These swatches only change the canvas behind the transparent artwork; they do not select a removal color. Alternatives such as mixing them into the catalog list would confuse product colors with generic inspection backgrounds.

### Stage each removal against the current draft

Maintain an ordered in-memory collection of successfully staged `GlobalColorRemovalParameters` in the editor view model. A separate Remove color command is enabled only when the selected color has a fresh valid preview, at least one match, and leaves visible pixels. Staging commits the previewed removal to the draft, clears the current selection, and displays the resulting draft without the candidate overlay. Subsequent coordinate sampling, catalog/quick color selection, and preview generation operate on the draft after all staged removals. Invalid, stale, no-match, or all-visible-pixel previews cannot be staged.

Keep raster decoding and transformation behind the Application processor contract and ImageSharp Integration implementation. Extend the application service/processor so a draft can be rendered and sampled after an ordered sequence of removals, and Apply can render that same sequence plus any placement adjustment into one persisted output. The App holds only parameters and display bitmaps returned by the service; it does not reference ImageSharp or manipulate pixels. Apply success closes the editor as today; a persistence failure leaves both the editor and in-memory draft available. Cancel disposes the draft and performs no persistence.

This uses a sequence of removal operations because the user can pick a new color from the newly transparent result. A single final color/tolerance cannot represent that workflow. The original managed image remains the input to deterministic replay, avoiding partially persisted intermediate files and keeping Cancel simple.

## Risks / Trade-offs

- **[Risk]** Sequential previews may decode and process a large image repeatedly. **Mitigation:** retain cancellation/generation guards, use the existing decode/size limits, debounce setting changes, and keep Apply as one final persisted operation. Avoid introducing a second persistent file per staged color.
- **[Risk]** A later color may overlap a color removed earlier. **Mitigation:** preview and sample against the current draft, whose removed pixels are transparent and ignored by the existing matcher.
- **[Risk]** Printify may provide several display hexes for one catalog value. **Mitigation:** use the first valid value consistently as a representative swatch and keep all processing local.
- **[Risk]** The fixed quick colors may be mistaken for catalog garment colors. **Mitigation:** visually group them under a distinct “Quick colors” label in the Display background expander.

## Migration Plan

No schema migration is required. New catalog imports write a display hex already supported by the current metadata reader; existing values without it remain unavailable until catalog refresh/import. Rollback is a code rollback; no intermediate removal files are persisted.

## Open Questions

None. The five swatch values, placement, staging behavior, unchanged background default, and no-undo scope are settled by the request and this design.

## Implementation Plan

1. **Printify color mapping**
   - Update `src/FusionCanvas.Integration/Stores/Printify/PrintifyCatalogClient.cs` option-value parsing to support `colors` arrays while retaining `hex` and `hex_color` compatibility.
   - Keep valid-hex normalization/validation in the existing Printify import mapping in `src/FusionCanvas.Application/Stores/Printify/PrintifyCatalogImportService.cs`; persist the representative value in the current metadata shape.
   - Add focused parser/import tests under `tests/FusionCanvas.Integration.Tests/Stores/Printify/` and `tests/FusionCanvas.Application.Tests/Stores/Printify/`.

2. **Draft processing contract**
   - Extend `IGlobalColorRemovalProcessor` and `ImageSharpGlobalColorRemovalProcessor` under `src/FusionCanvas.Application/DesignFiles/` and `src/FusionCanvas.Integration/Files/` to replay an ordered removal collection, render the current draft, overlay a candidate removal, sample the current draft, and produce the cumulative applied PNG.
   - Extend `IGlobalColorRemovalService` and `GlobalColorRemovalService` to expose the draft preview/sample operations and pass the ordered collection through `ApplyEditsAsync`.
   - Preserve current zero-alpha matching rules, tolerance semantics, placement transform, managed output cleanup, source preservation, and cancellation behavior.
   - Add focused processor and application-service tests for sequential colors, sampling after an earlier removal, placement combined with removals, persistence failure, and cancellation.

3. **Editor controls and state**
   - Update `GlobalColorRemovalViewModel.cs` to track staged parameters, gate Remove color on the valid current preview, clear selected-color preview after staging, display the cumulative draft, and apply the whole collection with placement edits.
   - Update `GlobalColorRemovalWindow.axaml` and its code-behind to put Remove color at the bottom of the editing controls below the tolerance explanation, with an accessible name and busy/validity enablement.
   - Add the five fixed quick background swatches to the area between the RGB sliders and the catalog swatches. Keep catalog swatches and sliders synchronized, preserve the current white/enabled initial background, and show a helpful unavailable tooltip when Printify has no usable hex.
   - Add Avalonia headless view-model/view coverage for picker, quick backgrounds, repeated staging, Apply/Cancel, busy state, keyboard access, and recoverable errors.

4. **Acceptance verification and completion**
   - Map each scenario in `specs/design-artwork-color-editing/spec.md` to focused deterministic evidence in `verification.md`.
   - Run strict `openspec validate` and the repository solution baseline `dotnet test .\\FusionCanvas.sln`; review the changed scope for spec drift and report any environment-limited checks.
   - Appium plan: zero real-desktop journeys. The affected workflow has no OS/native boundary, and the complete ordered interaction plus durable outcome is deterministic in the headless/lower-layer test harness. No scenario-pack placement or cadence applies.

## Acceptance-to-Verification Mapping

| Acceptance scenario | Planned verification |
| --- | --- |
| Printify `colors` hex becomes an enabled catalog swatch | Catalog client parser test with the documented array shape, import metadata test, and focused view-model option-state test |
| Missing/unusable catalog hex is not guessed | Parser/import tests for absent and invalid values plus unavailable swatch state assertion |
| Quick background changes preview without editing artwork | Avalonia headless interaction test for all five swatches, synchronized RGB/hex, and unchanged draft/removal count |
| One removal stages without closing or persisting | App view-model/headless interaction test with a deterministic preview service, and service test asserting no persistence during preview/staging |
| Repeated removal previews/sample use current draft | Processor and service tests with sequential colors, plus headless workflow selecting and staging twice |
| No-match/all-visible candidates cannot stage | View-model and service/processor tests for both blocked preview results |
| Apply persists cumulative removal and placement once | Application isolated-store test asserting one cumulative derived output/persistence operation, with resulting PNG pixels verified |
| Cancel discards staged draft | Headless editor interaction test and application test asserting no workspace write |
| Persistence failure preserves editor draft/source | Application failure-cleanup test and view-model recoverable-error state test |
