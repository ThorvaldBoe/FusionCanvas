## 1. Catalog color source

- [x] 1.1 Load every active Color value for the Item's configured active Offering, independent of Listing Color selection, in catalog order; add focused Application tests for inclusion and scope.

## 2. Edit preview controls

- [x] 2.1 Add a default-enabled preview background toggle that reveals checkerboard transparency when disabled and preserves the last selected color when re-enabled.
- [x] 2.2 Update color controls and empty-state copy for catalog colors; add view-model and Avalonia headless coverage for toggle, color selection, disabled controls, and display-only behavior.

## 3. Acceptance and delivery gates

- [x] 3.1 Map every scenario in the delta spec to focused evidence in `verification.md`; review changed-scope behavior and Appium eligibility.
- [x] 3.2 Run focused Application and App tests, strict `openspec validate`, and `dotnet test .\\FusionCanvas.sln -m:1`; record exact results and limitations in `verification.md`.
