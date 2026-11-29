## 1. Combined image processing

- [x] 1.1 Extend the Application-facing edit contract to accept optional target artwork bounds and support placement-only, color-only, and combined requests.
- [x] 1.2 Compose color removal and bounds transformation in memory in Integration while preserving source canvas dimensions, alpha, safety limits, and cancellation.
- [x] 1.3 Cover color-only and placement operations, combined transform ordering, clipping, fully transparent input, and all-visible-pixel removal across Integration, Application, and App tests.

## 2. Single-result persistence

- [x] 2.1 Update Application orchestration to persist one result, update the slot assignment once, retain the original asset/file, and clean staged outputs on failure.
- [x] 2.2 Add isolated Application tests for editability, source preservation, result relationship and assignment, cancellation, no-op/invalid edits, and persistence cleanup.

## 3. Unified Edit surface

- [x] 3.1 Rename Design actions, accessible names, window title, and heading to Edit.
- [x] 3.2 Load transparency bounds in the editor and reuse the adjustment surface with a blue outline, proportional resize, and move controls.
- [x] 3.3 Coordinate color and bounds drafts, live preview state, Apply/Cancel, dismissal confirmation, busy/error behavior, and focus return.
- [x] 3.4 Add view-model tests and deterministic Avalonia headless coverage for construction, bounds, routed move/resize, color controls, display-only custom RGB and Listing Color swatches/tooltips, combined Apply, cancel, focus, and errors.

## 4. Acceptance and delivery gates

- [x] 4.1 Map every scenario from both delta specs to test or inspection evidence in `verification.md`.
- [x] 4.2 Review source preservation, assignment integrity, image safety limits, accessibility, and changed-scope spec/code drift; fix any mismatch.
- [x] 4.3 Run focused changed-scope tests and strict `openspec validate`.
- [x] 4.4 Run the solution baseline `dotnet test .\\FusionCanvas.sln -m:1` and record results.
