# Verification

## Acceptance evidence

| Scenario | Method | Result | Evidence / limitation |
| --- | --- | --- | --- |
| Disable preview background and reveal checkerboard | Avalonia headless view test | Pass | `GlobalColorRemovalTests.Window_BackgroundToggleRevealsCheckerboardAndDisablesColorControls` asserts the rendered surface has no backdrop and its RGB controls are effectively disabled. |
| Re-enable background and restore prior color | View-model and Avalonia headless tests | Pass | `GlobalColorRemovalTests.ViewModel_BackgroundToggleShowsTransparencyAndPreservesSelectedColor` and the rendered toggle test verify retained RGB. |
| Preview a catalog Color not selected for Listing | Application and App tests | Pass | `DesignStageServiceTests.LoadDesignStageStateAsync_UsesAllCurrentOfferingCatalogColors` includes Black although only Navy and Heather Gray are Listing selections; the App test verifies preview color state remains display-only. |
| Custom RGB changes enabled preview backdrop only | View-model test | Pass | `GlobalColorRemovalTests.ViewModel_DisplayBackgroundColorsDoNotDirtyArtworkEdits` verifies RGB composition and unchanged dirty/Apply state. |
| Color with missing or malformed RGB remains unavailable | Application and App tests | Pass | `LoadDesignStageStateAsync_UsesAllCurrentOfferingCatalogColors` retains Heather Gray with null parsed RGB; `ViewModel_DisplayBackgroundColorsDoNotDirtyArtworkEdits` checks its disabled state and tooltip. |
| No Offering catalog colors | Avalonia headless view test | Pass | `GlobalColorRemovalTests.Window_ShowsHelpfulMessageWhenOfferingHasNoColorOptions` asserts the rendered empty message. |
| Appium journey | Not applicable | N/A | No native OS seam; rendered controls, presentation state, and Application catalog resolution are covered deterministically. |

## Commands

- `dotnet build .\tests\FusionCanvas.App.Tests\FusionCanvas.App.Tests.csproj --no-restore -m:1 -v:q -p:WarningLevel=0` — Pass, 0 errors. NuGet vulnerability-feed warning `NU1900` because `api.nuget.org` could not be reached.
- `dotnet .\tests\FusionCanvas.App.Tests\bin\Debug\net10.0\FusionCanvas.App.Tests.dll -class FusionCanvas.App.Tests.GlobalColorRemovalTests -reporter verbose` — Pass, 10 tests, 0 failed.
- `dotnet test .\FusionCanvas.sln -m:1` — Pass: Domain 306, Application 747, Integration 476, App 1,074, UiDescription 29 (2,632 total). Restore emitted `NU1900` vulnerability-feed warnings because `api.nuget.org` was unreachable; test/build warnings in existing unrelated files are unchanged.
- `openspec validate edit-artwork-preview-backgrounds --strict` — Pass.
- `git diff --check` — Pass.

## Review notes

- No schema migration, persistence change, or new dependency.
- The preview background defaults to enabled with white selected. Disabling it returns `null` to the preview surface, exposing its existing checkerboard, while retaining RGB for re-enable.
- Catalog swatches are limited to active Color values in the Item's configured active Offering and retain catalog sort order. Listing selection is not required.
- Backdrop and color choice remain presentation-only; neither affects the processor request, source asset, image draft dirty state, nor Apply enablement.
