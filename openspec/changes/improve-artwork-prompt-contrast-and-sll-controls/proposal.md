## Why

Generated artwork can ignore a simple light/dark setting by using dark text and outlining it, reducing legibility on the intended product. Creators also need a way to selectively add composition help from the current SLL when the default creative brief is not enough.

## What Changes

- Add an Item-level, default-off `Include SLL` option in the existing collapsed `Image prompt and contrast` pane. When enabled, the default prompt receives a concise natural-language layout summary from the current valid SLL; never pass its raw ASCII sketch.
- Make the contrast instruction distinguish text from illustration: text uses the selected light or dark colors and has no outline; the illustration may retain natural dark colors, but details that would blend into the product must have a clearly contrasting outline.
- Keep prompt edits intact when contrast or SLL inclusion changes. Rebuild the prompt from current source values when the creator resets to default.
- Continue excluding stale or invalid SLL guidance and keep artwork contrast independent from background transparency.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `design-artwork-prompting`: Add optional SLL composition guidance and explicit text-versus-illustration contrast rules to the editable artwork prompt workflow.

## Impact

- Application prompt compiler and builder; Design-stage Item preference persistence and view model; the existing `Image prompt and contrast` pane in `MainWindow.axaml`.
- `design-artwork-prompting` delta spec and focused Application, App view-model, and Avalonia headless view tests. No external API or schema migration is expected; the new metadata preference defaults to false when absent.
- The frequent workflow remains in the Design stage. The new checkbox is progressively disclosed in the existing collapsed prompt pane. Its choice is saved with the Item; contrast changes retain current custom prompt text, while reset rebuilds the default using both current settings.
- Verification will cover both contrast modes, default-off and enabled SLL behavior, stale/malformed SLL exclusion, preference persistence/reload, and preservation/reset of custom prompt edits. The module remains limited to prompt controls and compilation.
