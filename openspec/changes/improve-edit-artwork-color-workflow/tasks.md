## 1. Catalog color display

- [x] 1.1 Parse valid Printify `colors` hex arrays while preserving legacy hex fields, and add focused parser/import coverage.
- [x] 1.2 Verify imported metadata and editor swatches display valid catalog values and leave invalid values unavailable.

## 2. Cumulative removal draft

- [x] 2.1 Extend the application processor/service contracts to render, sample, preview, and apply an ordered removal draft without persisting intermediate results.
- [x] 2.2 Implement sequential draft rendering and final output in the ImageSharp processor; add focused sequential-color, transparent-pixel, cancellation, and output tests.
- [x] 2.3 Update the application service to coordinate cumulative removals and placement in one final persistence operation; add persistence, cancellation, and failure-cleanup tests.

## 3. Edit artwork controls

- [x] 3.1 Update the editor view model so Remove color stages only a valid current preview against the draft and preserves all staged operations through Apply failure.
- [x] 3.2 Add the Remove color action after the tolerance explanation and five labeled quick background swatches between RGB sliders and catalog colors.
- [x] 3.3 Add Avalonia headless coverage for catalog/quick swatches, repeated removal, Apply, Cancel, busy state, keyboard access, and recoverable errors.

## 4. Completion gates

- [x] 4.1 Review every acceptance scenario, update `verification.md` with criterion-level method, result, evidence, and limitations, and correct any failures.
- [x] 4.2 Run strict OpenSpec validation and `dotnet test .\FusionCanvas.sln`; review changed-scope spec drift and relevant architecture, persistence, and UI risks.
