# Verification Plan

Verified 2026-11-29. The compiled prompt is deterministic and tests validate its content; image-provider adherence to prose instructions remains outside deterministic test coverage.

| Acceptance criterion | Planned verification | Result |
|---|---|---|
| Default prompt remains deterministic and omits SLL guidance when the preference is absent/off | `ArtworkPromptCompilerTests.BuildDefault_UsesCurrentContextAndSeparatesContrastFromBackground`; repeated compilation equality assertion | PASS |
| Enabled current SLL contributes concise composition and relationship prose but never raw ASCII | `ArtworkPromptCompilerTests.BuildDefault_IncludesOnlyConciseSllProseWhenEnabled` | PASS |
| Stale, malformed, and phrase-invalid SLL guidance is omitted even when preference is enabled | `ArtworkPromptCompilerTests.BuildDefault_OmitsStaleSllCompositionAndUsesDarkOnLightDirection`, `BuildDefault_OmitsMalformedSllComposition`, and `BuildDefault_OmitsPhraseInvalidSllComposition` | PASS |
| SLL preference persists with Item and reloads; default for existing Items is false | `DesignStageServiceTests.ArtworkPromptPreferences_PersistOverrideContrastAndAdjustmentThenResetFromCurrentContext`; `DesignStageToolViewModelTests.IncludeSllCompositionGuidance_DefaultsOffAndPersistsWithoutReplacingCustomPrompt` | PASS |
| Preference changes preserve custom prompt text; Reset uses current saved sources and preferences | Same service and view-model tests; reset clears override and compiles updated Idea with saved preference | PASS |
| Light on dark text is light and unoutlined; dark graphic details may remain with conditional light outline | `ArtworkPromptCompilerTests.BuildDefault_UsesCurrentContextAndSeparatesContrastFromBackground` | PASS |
| Dark on light text is dark and unoutlined; light graphic details may remain with conditional dark outline | `ArtworkPromptCompilerTests.BuildDefault_OmitsStaleSllCompositionAndUsesDarkOnLightDirection` | PASS |
| Contrast remains independent of transparent background setting | Service test confirms `PersistedTransparentBackground` is unchanged after saving contrast and SLL preference | PASS |
| UI control is accessible, bound, and disabled when read-only | `DesignStageToolHeadlessTests.ArtworkGenerationSection_ExposesTargetAndTransparencyControls` | PASS |
| No regressions across the solution | `dotnet test .\FusionCanvas.sln`: Domain 306, Application 749, App 1,073, Integration 476, UI Description 29; 2,633 passed, 0 failed, 0 skipped | PASS |
| Change artifacts conform to OpenSpec | `openspec validate "improve-artwork-prompt-contrast-and-sll-controls" --strict` | PASS |

`git diff --check` also passed. Full-suite output includes existing xUnit analyzer warnings and Microsoft Testing Platform warnings; no test failures resulted.
