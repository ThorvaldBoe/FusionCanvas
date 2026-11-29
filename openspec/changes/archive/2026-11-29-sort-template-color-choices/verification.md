# Verification

## Acceptance Scenarios

| Scenario | Method | Result | Evidence / limitation |
| --- | --- | --- | --- |
| No selection shows alphabetic order | Focused view-model test | Passed | `TemplateColorSearchFiltersCaseInsensitivelyAndOrdersSelectedColorsFirst` asserts alphabetical order with no selection. |
| Selected colors appear first, each group alphabetized | Focused view-model test | Passed | The same test asserts selected-first ordering after selection. |
| Selection changes refresh ordering | Focused view-model test and code inspection | Passed | `ChoiceSelectionChanged` refreshes filtered choices for template-color selections; the test confirms the resulting order. |
| Search retains selected-first alphabetical order and hidden selection | Focused view-model test and solution baseline | Passed | Filtering precedes the ordering projection; the existing hidden-selection test remains. |

## Validation

- `openspec validate sort-template-color-choices` — passed.
- `dotnet build .\src\FusionCanvas.App\FusionCanvas.App.csproj` — passed with 0 warnings and 0 errors.
- `dotnet build .\tests\FusionCanvas.App.Tests\FusionCanvas.App.Tests.csproj --no-restore` — passed with 0 errors; existing warnings remain.
- `dotnet test .\tests\FusionCanvas.App.Tests\FusionCanvas.App.Tests.csproj --filter "FullyQualifiedName~TemplateColorSearchFiltersCaseInsensitivelyAndOrdersSelectedColorsFirst"` — passed (run directly through the xUnit v3 runner because the MSBuild filter is ignored by Microsoft Testing Platform).
- `dotnet test .\FusionCanvas.sln` — passed: 2,583 passed, 0 failed, 0 skipped.

The first full baseline run exposed an incorrect expected label in the new assertion. The label expectation was corrected and both the focused test and full baseline passed afterward.
