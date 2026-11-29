# Verification

## Acceptance evidence

| Scenario | Evidence | Result |
| --- | --- | --- |
| Edit entry label, readonly state, accessible controls, and window construction | `DesignStageToolHeadlessTests.ConfiguredState_AssignedArtwork_ExposesEnlargeDownloadRemoveAndReplace`; `GlobalColorRemovalTests.Window_RendersAccessibleControlsAndApplyClosesTheWindow`; `GlobalColorRemovalTests.DesignSlot_DisablesColorRemovalWithValidationReason` | Pass |
| Initial nontransparent bounds, all-transparent state, and placement-only Apply enablement | `GlobalColorRemovalTests.ViewModel_AppliesPlacementOnlyWithoutRequiringColorSelection`; `ImageSharpArtworkImageProcessorTests` | Pass |
| Pointer movement and Ctrl-click color sampling | `GlobalColorRemovalTests.Window_RoutedPointerMovesBoundsAndCtrlClickSelectsColor` | Pass |
| Keyboard movement and proportional resize | `DesignPreviewWindowTests.AdjustmentSurface_KeyboardMovesAndThenResizesProportionally` | Pass |
| Selected Listing Color palette, invalid RGB help, RGB editing, and display-only state | `GlobalColorRemovalTests.ViewModel_DisplayBackgroundColorsDoNotDirtyArtworkEdits`; `DesignStageServiceTests.LoadDesignStageStateAsync_UsesCurrentCatalogColors` | Pass |
| Color picking, tolerance, no-match/all-removed guards, and cancellation | `GlobalColorRemovalTests.ViewModel_UsesHexColorAndPreventsApplyUntilPreviewIsValid`; `GlobalColorRemovalTests.ClosingWindow_CancelsInProgressApply`; `GlobalColorRemovalServiceTests.ApplyAsync_RejectsWhenAllVisibleArtworkWouldBeRemoved` | Pass |
| Placement-only, color-only, and combined rendering/persistence | `GlobalColorRemovalTests.ViewModel_AppliesPlacementOnlyWithoutRequiringColorSelection`; `GlobalColorRemovalServiceTests.ApplyAsync_CreatesDerivedAssetAndPreservesSource`; `GlobalColorRemovalServiceTests.ApplyEditsAsync_CombinesColorRemovalAndPlacementIntoOneSavedResult` | Pass |
| Source, file, and slot preservation when persistence fails | `GlobalColorRemovalServiceTests.ApplyAsync_CleansOutputWhenWorkspacePersistenceFails` | Pass |
| Empty, readonly, off-canvas, cancel, and close-draft behavior | Focused view-model and existing Design-stage tests | Pass |
| OpenSpec change validity | `openspec validate edit-design-artwork-tool --strict` | Pass |

## Commands

- `dotnet build .\tests\FusionCanvas.App.Tests\FusionCanvas.App.Tests.csproj --no-restore -m:1 -v:q -p:WarningLevel=0` — Pass, 0 errors. NuGet vulnerability feed warning `NU1900` because `https://api.nuget.org/v3/index.json` was unreachable.
- `dotnet .\tests\FusionCanvas.App.Tests\bin\Debug\net10.0\FusionCanvas.App.Tests.dll -class FusionCanvas.App.Tests.GlobalColorRemovalTests -reporter verbose` — Pass, 7 tests, 0 failed.
- `openspec validate edit-design-artwork-tool --strict` — Pass.
- `dotnet test .\FusionCanvas.sln -m:1` — Pass after updating a stale Design-stage accessibility assertion and making its cancellation assertion accept derived cancellation exceptions. Application: 744 passed; Integration: 476 passed; App headless: 1,066 passed; UI description: 29 passed. NuGet vulnerability-feed warnings (`NU1900`) remain because `api.nuget.org` is unreachable.

## Review notes

- No schema migration or new dependency.
- Output is rendered in memory, then saved once and attached to the same Design slot; source asset and file remain available.
- A changed placement draft that leaves no intersection with the canvas disables Apply. The application also verifies that rendered output retains visible pixels before persistence.
- Real-desktop Appium coverage is not applicable: routed pointer and keyboard interaction, rendering, and workspace persistence have deterministic lower-layer or headless test seams.
