## MODIFIED Requirements

### Requirement: Design artwork prompt is generated from current creative context and can be edited
FusionCanvas SHALL build a deterministic default image prompt from the current Item Concept Triangle, its linked Niche context in Store settings, applicable current composition guidance, contrast choice, and print constraints. FusionCanvas SHALL present the prompt in the Design stage before generation, send the exact current prompt text to the image provider, preserve a creator-edited prompt with the Item, and provide an explicit reset action that replaces the edited prompt with a newly built default from current saved context. Invalid or stale composition guidance SHALL NOT introduce obsolete creative assumptions into the default prompt. The Design stage SHALL provide an Item-level `Include SLL composition guidance` option in the existing image prompt and contrast pane. The option SHALL default to off, persist with the Item, and when enabled SHALL add only a concise natural-language layout summary from the current valid SLL. It SHALL NOT insert the raw ASCII sketch. Changing this option SHALL preserve a creator-edited prompt; resetting to default SHALL rebuild from current saved context and the current option value.

#### Scenario: Current default prompt reflects Concept and Store settings
- **WHEN** a creator opens Design for an Item with saved concept values and linked Niche settings
- **THEN** the prompt editor shows a default prompt containing the current idea, exact phrase, graphic direction, applicable niche tone and visual guidance, selected contrast, target design area, and print constraints
- **AND** repeated compilation with the same workspace state produces the same prompt
- **AND** the default does not repeat the entire Design Triangle from SLL or include product/style assumptions from SLL as composition instructions
- **AND** the default omits SLL composition guidance when `Include SLL composition guidance` is off

#### Scenario: Creator enables concise current SLL composition guidance
- **WHEN** a creator enables `Include SLL composition guidance` for an Item with a current, valid SLL
- **THEN** the Item's default prompt includes a concise natural-language layout summary from the SLL composition note and relationship
- **AND** the prompt does not contain the raw ASCII sketch
- **AND** the preference remains enabled when the Item is reopened

#### Scenario: SLL composition guidance defaults off and remains unavailable when stale or invalid
- **WHEN** an Item has no saved SLL preference or has stale, malformed, or phrase-invalid SLL data
- **THEN** `Include SLL composition guidance` is off by default when no preference exists
- **AND** the default prompt omits SLL composition guidance even if the option is enabled
- **AND** the current Concept values and linked Niche settings remain available to the prompt

#### Scenario: Creator edits and uses the image prompt
- **WHEN** a creator edits the prompt and generates artwork
- **THEN** the exact edited text is sent as the image-generation prompt
- **AND** the edited prompt is saved with the Item and restored when Design is reopened

#### Scenario: Creator resets the prompt after source settings change
- **WHEN** Concept, linked Niche settings, or the SLL inclusion preference have changed since the prompt was edited and the creator chooses Reset to default
- **THEN** FusionCanvas rebuilds the prompt from the current saved source values, current contrast choice, and current SLL inclusion preference
- **AND** replaces the saved edit with that newly built default

#### Scenario: Prompt default excludes stale SLL guidance
- **WHEN** the saved SLL source fingerprint does not match the current Concept Triangle
- **THEN** the default prompt omits SLL composition guidance
- **AND** retains the current Concept values and linked Niche settings

### Requirement: Design artwork contrast is independent from image background transparency
FusionCanvas SHALL let the creator choose Light on dark or Dark on light contrast for an Item. The selected choice SHALL be represented in the default prompt as distinct text and illustration color directions, SHALL persist with the Item, and SHALL remain separate from the transparent or opaque image background option. In Light on dark mode, text SHALL use light colors and SHALL have no outline; illustration details MAY use dark colors when needed for recognizable or natural coloring, but dark details that would blend into the dark product SHALL have a clear light outline. In Dark on light mode, text SHALL use dark colors and SHALL have no outline; illustration details MAY use light colors when needed for recognizable or natural coloring, but light details that would blend into the light product SHALL have a clear dark outline.

#### Scenario: Creator chooses Light on dark
- **WHEN** Light on dark is selected before using the default prompt
- **THEN** the default prompt explicitly directs text to use light colors without an outline
- **AND** allows illustration details to retain necessary dark colors while requiring a clear light outline where those details would blend into a dark product
- **AND** the choice does not request a dark background fill

#### Scenario: Creator chooses Dark on light
- **WHEN** Dark on light is selected before using the default prompt
- **THEN** the default prompt explicitly directs text to use dark colors without an outline
- **AND** allows illustration details to retain necessary light colors while requiring a clear dark outline where those details would blend into a light product
- **AND** the choice does not request a light background fill

#### Scenario: Creator edits the contrast-bearing prompt
- **WHEN** a creator changes contrast while the generated default prompt is active
- **THEN** the current prompt reflects the new text and illustration contrast directions before generation
- **AND** the choice is restored when Design is reopened

#### Scenario: Contrast and image background transparency remain independent
- **WHEN** a creator changes the artwork contrast choice
- **THEN** the selected image background transparency setting is unchanged
