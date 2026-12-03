## ADDED Requirements

### Requirement: Edit artwork shows available display background colors
The Edit artwork window SHALL display available Printify catalog color swatches using display hex values provided by catalog color option data. It SHALL also provide fixed quick-select background colors for black, white, dark blue, dark green, and dark red between the RGB sliders and catalog colors. Selecting any available swatch SHALL update the preview background without changing artwork pixels. Catalog values with no usable display hex SHALL remain unavailable and SHALL NOT be assigned a guessed color. The existing background visibility and initial selection behavior SHALL remain unchanged.

#### Scenario: Printify catalog supplies color hex values in colors
- **WHEN** a color option value contains one or more valid hex strings in its `colors` field
- **THEN** FusionCanvas stores a usable display hex for that option value
- **AND** the Edit artwork window enables its catalog swatch and displays the supplied color

#### Scenario: Catalog color has no usable display hex
- **WHEN** a catalog color option has no valid display hex value
- **THEN** FusionCanvas identifies that swatch as unavailable
- **AND** does not substitute a guessed color

#### Scenario: Creator selects a quick background color
- **WHEN** the creator selects one of the five quick-select background colors
- **THEN** the preview uses that color behind the artwork
- **AND** the selected background hex and RGB sliders reflect that color
- **AND** no artwork pixels are changed

### Requirement: Color removals remain a repeatable draft until Apply
The Edit artwork window SHALL provide a separate **Remove color** action after the color tolerance and its explanatory text. Activating it with a valid removal preview SHALL stage that color removal in the current editor draft without persisting workspace data or closing the window. The creator SHALL be able to select another color from the current draft image, adjust tolerance, and stage additional removals. Apply SHALL persist the staged removals and any artwork placement adjustment together. Cancel SHALL discard all staged removals and placement adjustments.

#### Scenario: Creator stages a color removal
- **WHEN** the creator chooses a color and tolerance whose preview removes at least one pixel while leaving visible artwork, then activates Remove color
- **THEN** matching pixels are transparent in the editor's current draft preview
- **AND** the editor remains open with the removal staged only in memory
- **AND** Apply remains available for the staged draft

#### Scenario: Creator removes multiple colors
- **WHEN** the creator stages one color removal and then stages another color from the updated draft image
- **THEN** the second preview and sample use the image after the first staged removal
- **AND** the draft contains both removals
- **AND** the creator can continue staging further valid removals before Apply

#### Scenario: Selected color cannot be staged
- **WHEN** the current color and tolerance match no visible pixels or would remove all remaining visible artwork
- **THEN** Remove color is unavailable
- **AND** the editor explains the reason
- **AND** the draft remains unchanged

#### Scenario: Creator applies a staged color-removal draft
- **WHEN** the creator activates Apply after staging one or more removals
- **THEN** FusionCanvas persists the cumulative removals and any placement adjustment as one edit
- **AND** the editor closes only after persistence succeeds

#### Scenario: Creator cancels a staged color-removal draft
- **WHEN** the creator activates Cancel after staging one or more removals
- **THEN** all staged removals and placement changes are discarded
- **AND** workspace artwork and related images remain unchanged

#### Scenario: Persistence fails after staging removals
- **WHEN** Apply cannot persist the cumulative edit
- **THEN** the editor remains open with the staged draft intact
- **AND** FusionCanvas reports a recoverable error without changing the current artwork
