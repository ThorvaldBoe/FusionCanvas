## MODIFIED Requirements

### Requirement: Design artwork contrast is independent from image background transparency
FusionCanvas SHALL let the creator choose Light on dark or Dark on light contrast for an Item. When an editable Item has no saved contrast, its first Design-stage load SHALL initialize and persist the Store's current default contrast, or Dark on light when the Store has no valid default. Once initialized, the contrast SHALL persist with the Item and SHALL NOT change when the Store default changes. A read-only Item with no saved contrast SHALL display its Store default, or Dark on light when no valid Store default exists, without mutating the Item. The selected choice SHALL appear as the first instruction in the compiled default prompt, using explicit light-colored artwork intended for a dark background or dark-colored artwork intended for a light background wording. Text SHALL use the selected light or dark colors with no outline. Illustration details MAY retain natural colors, with a clear contrasting outline only where they would blend into the intended background. The prompt SHALL also state that the image background remains transparent or empty and SHALL NOT request a dark or light background fill. Contrast SHALL remain independent from the transparent or opaque image background option.

#### Scenario: Editable design inherits and saves the Store default
- **WHEN** an editable Item without a saved artwork contrast is opened in Design for the first time
- **THEN** FusionCanvas initializes the Item contrast from its Store's valid default
- **AND** persists that contrast with the Item
- **AND** places the matching direction before all other instructions in the compiled default prompt

#### Scenario: Existing design keeps its saved contrast when Store default changes
- **WHEN** an Item already has a saved artwork contrast and its Store default is changed
- **THEN** the Item retains its saved contrast when Design is reopened
- **AND** the compiled default prompt uses the Item's saved choice

#### Scenario: Store has no valid contrast default
- **WHEN** an editable Item without a saved artwork contrast is opened in Design and its Store has no valid saved default
- **THEN** FusionCanvas initializes and persists Dark on light for that Item

#### Scenario: Read-only design does not persist an inherited contrast
- **WHEN** a read-only Item without a saved artwork contrast is opened in Design
- **THEN** FusionCanvas displays the Store default, or Dark on light when no valid Store default exists
- **AND** the Item's metadata remains unchanged

#### Scenario: Creator chooses Light on dark
- **WHEN** Light on dark is selected before using the default prompt
- **THEN** the first prompt instruction directs the model to use light-colored foreground artwork intended for a dark background
- **AND** the prompt keeps the image background transparent or empty and does not request a dark fill

#### Scenario: Creator chooses Dark on light
- **WHEN** Dark on light is selected before using the default prompt
- **THEN** the first prompt instruction directs the model to use dark-colored foreground artwork intended for a light background
- **AND** the prompt keeps the image background transparent or empty and does not request a light fill

#### Scenario: Creator edits the contrast-bearing prompt
- **WHEN** the creator changes contrast while using the generated default prompt
- **THEN** the current prompt reflects the new first-line contrast direction before generation
- **AND** the choice is restored when Design is reopened

#### Scenario: Contrast remains independent from image background transparency
- **WHEN** a creator changes the artwork contrast choice
- **THEN** the selected image background transparency setting is unchanged
