# Verification

## Acceptance Criteria

| Scenario | Method and evidence | Result |
| --- | --- | --- |
| Printify `colors` hex becomes an enabled catalog swatch | `PrintifyCatalogClientTests.GroupsShopProductsByBlueprintAndLoadsFullCatalogVariantsForEveryUsedProvider` covers a value with an invalid entry followed by valid colors; `ViewModel_DisplayBackgroundColorsDoNotDirtyArtworkEdits` covers usable and unmapped swatches. | Pass |
| Missing/unusable catalog hex is not guessed | `ViewModel_DisplayBackgroundColorsDoNotDirtyArtworkEdits` asserts the unmapped swatch remains unavailable with the RGB-unavailable explanation. | Pass |
| Quick background changes preview without editing artwork | `ViewModel_BackgroundToggleShowsTransparencyAndPreservesSelectedColor` checks the five hex values and that selecting them leaves the artwork clean; `Window_BackgroundToggleRevealsCheckerboardAndDisablesColorControls` covers the visible editor background controls. | Pass |
| One removal stages without closing or persisting | `ViewModel_TypingHexColorRequiresStageBeforeApply` and `Window_TypingHexIntoColorFieldRequiresRemoveColorBeforeApply` verify selection alone cannot Apply and Remove color stages the draft while the window remains open. | Pass |
| Repeated removal previews and sampling use the current draft | `ImageSharpGlobalColorRemovalProcessorTests.StagedRemovals_PreviewSampleAndApplyUseTheUpdatedDraft` verifies sequential preview, transparent-pixel sampling, and cumulative output; `ViewModel_StagesMultipleColorsAndAppliesThemTogether` verifies two staged selections reach Apply in order. | Pass |
| No-match/all-visible candidates cannot stage | `GlobalColorRemovalTests.ViewModel_NoMatchOrAllArtworkPreviewsCannotBeStaged` checks both blocked preview states and asserts neither draft nor Apply is enabled. | Pass |
| Apply persists cumulative removal with placement in one edit | `GlobalColorRemovalServiceTests.ApplyEditsAsync_CombinesColorRemovalAndPlacementIntoOneSavedResult` verifies one application of the removal list followed by placement and one managed save; processor sequence test verifies final pixels. | Pass |
| Cancel discards the staged draft | `GlobalColorRemovalTests.Window_CancelDiscardsStagedColorDraftWithoutApplying` stages a removal, cancels the editor, and verifies Apply was never called; draft rendering only calls the processor and does not persist. | Pass |
| Persistence failure preserves editor draft/source | Existing `GlobalColorRemovalServiceTests.ApplyAsync_CleansOutputWhenWorkspacePersistenceFails` verifies output cleanup and unchanged snapshot; editor Apply retains state on service failure. | Pass |

## Quality Gates

- `dotnet build .\FusionCanvas.sln --no-restore -m:1` — Pass, 0 errors. Existing analyzer warnings remain in unrelated test files.
- `dotnet test .\FusionCanvas.sln --no-restore -m:1` — Pass: 2,646 passed, 0 failed, 0 skipped across Domain (306), Application (749), Integration (477), App (1,085), and UI Description (29).
- `openspec validate improve-edit-artwork-color-workflow --strict --json` — Pass; no issues.
- Changed-scope drift review — Pass. The implementation follows the new capability delta; no accepted spec was edited directly. No migration, new external dependency, or Appium journey was introduced.
- Appium — Not warranted. The complete interaction has no native/OS boundary and is covered by the deterministic headless and lower-layer tests.

## Limitations

- Option values imported before this fix still have no stored display hex. Refresh/reimport the affected Printify catalog offering once so the corrected `colors` parser can populate its existing metadata field.
- NuGet vulnerability metadata could not reach `api.nuget.org` during restore, producing NU1900 warnings. Package restore and all build/test commands otherwise succeeded.
