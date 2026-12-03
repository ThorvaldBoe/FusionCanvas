## 1. Store Default Contrast

- [x] 1.1 Add a typed Store metadata key and read/write normalization for the default artwork contrast, preserving unrelated metadata and using Dark on light for missing or invalid values.
- [x] 1.2 Expose `Default artwork contrast for new designs` in Store Editor draft state and UI; persist through the existing Store save flow and disable editing for archived Stores.
- [x] 1.3 Add Store management and persistence tests for default initialization, selection/save/reload, archived read-only behavior, and unknown metadata preservation.

## 2. Item Contrast and Prompt Direction

- [x] 2.1 Initialize and persist an editable Item's contrast from its Store default on first Design load when Item metadata has no valid saved choice; retain the Item choice on later loads, honor read-only Item state, and keep the value stable when the Store default changes.
- [x] 2.2 Move the selected contrast direction to the first compiled prompt instruction and use explicit artwork-for-dark/light-background wording while retaining the transparent/empty background constraint.
- [x] 2.3 Add Application tests for first-use initialization, Item precedence, read-only and invalid-value fallback, both prompt directions and ordering, and contrast independence from image transparency and creator prompt overrides.

## 3. Design UI and Edit Artwork Placement

- [x] 3.1 Set a useful minimum width for the artwork style selector while preserving its existing two-way selection and per-Item persistence.
- [x] 3.2 Register the Edit artwork color-removal window under its own stable geometry key through the shared geometry registrar.
- [x] 3.3 Add focused Avalonia headless coverage for artwork selector sizing/binding, Store Editor default contrast binding/read-only state, and Edit artwork geometry registration/restoration.

## 4. Acceptance Verification and Delivery Gate

- [x] 4.1 Complete `verification.md` with evidence for every acceptance scenario and the scoped regression checks.
- [x] 4.2 Run focused affected tests, then `dotnet test .\FusionCanvas.sln`.
- [x] 4.3 Run strict OpenSpec validation and correct any artifact or implementation issues it reports.
