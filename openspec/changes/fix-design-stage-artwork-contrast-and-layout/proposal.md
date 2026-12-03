## Why

Design-stage artwork controls currently obscure long style names, describe contrast in terms of the product in wording that may be misread by image models, and provide no Store-level default for new designs. In addition, the Edit artwork window forgets its placement between openings, interrupting a repeated creative workflow.

## What Changes

- Give the Design-stage artwork style selector enough width to show the selected style clearly.
- Put the selected artwork contrast direction at the beginning of the compiled default prompt, using explicit light-on-dark or dark-on-light background wording while retaining transparent-background constraints.
- Add a per-Store default artwork contrast option. New designs inherit that value; each Item's contrast remains independently saved and takes precedence on subsequent opens.
- Register the Edit artwork color-removal window with the shared normal-state geometry persistence lifecycle.
- Keep other Edit Artwork window improvements outside this module.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `design-artwork-prompting`: Clarify and prioritize the contrast directions in the compiled prompt; use the Store default for Items without a saved contrast and retain saved per-Item choices.
- `store-management`: Let users set and persist the Store's default artwork contrast in Store Editor.
- `window-layout-persistence`: Include the Edit artwork color-removal window among non-transient windows with persisted normal geometry.

## Impact

- Design-stage prompt compilation, Item preference initialization, Store Editor presentation and persistence, and the shared secondary-window geometry registration path.
- Relevant areas include `ArtworkPromptBuilder`, `DesignStageService`, Store metadata editing, `GlobalColorRemovalWindow`, and focused Application, Integration, App, and headless view tests.
- Store defaults remain Store-scoped workspace data. Existing Items with saved contrast are unchanged; Items without a saved contrast resolve to their Store's configured value, falling back to the current Dark on light default when the Store has no valid preference.
- Verification covers prompt direction and order, Store default persistence and Item precedence, selector visibility, and window geometry lifecycle. No Appium journey is warranted for these compact preference and editor adjustments; deterministic lower-layer and Avalonia headless coverage will address the UI and window registration risks.
