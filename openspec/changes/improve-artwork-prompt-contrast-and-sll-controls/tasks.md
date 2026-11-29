## 1. Prompt Preferences and Compilation

- [x] 1.1 Add a default-off Item metadata preference for including SLL composition guidance and thread it through Design state, persistence, and default prompt compilation.
- [x] 1.2 Include only current valid SLL composition and relationship prose when enabled; preserve existing stale/invalid validation and exclude the ASCII sketch.
- [x] 1.3 Update prompt contrast instructions so text uses the selected light/dark color without outlines and illustration details use a contrasting outline only where needed.
- [x] 1.4 Preserve custom prompt text when preferences change and ensure reset recompiles from current sources and preferences.

## 2. Design Stage Control

- [x] 2.1 Add the accessible `Include SLL composition guidance` checkbox and explanatory text to the existing Image prompt and contrast expander; match current read-only behavior.
- [x] 2.2 Add focused Avalonia headless coverage for control binding, accessibility identity, and read-only disabling.

## 3. Verification and Completion

- [x] 3.1 Add or update focused Application and App tests for both contrast modes, SLL preference default/enabled/stale/invalid behavior, persistence/reload, custom prompt preservation, reset, and transparency independence.
- [x] 3.2 Run the solution test baseline with `dotnet test .\FusionCanvas.sln` and resolve any failures.
- [x] 3.3 Complete criterion-level verification evidence in `verification.md` and run strict OpenSpec validation for the change.
- [x] 3.4 Perform scoped completion QA for affected prompt compilation, Item metadata persistence, and Design-stage UI behavior.
