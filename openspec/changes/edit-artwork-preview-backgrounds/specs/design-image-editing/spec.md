## MODIFIED Requirements

### Requirement: Edit previews artwork on temporary background colors
The Edit surface SHALL allow the creator to enable or disable a temporary display background using an explicit control. When disabled, transparent artwork SHALL be shown over the transparent checkerboard. When enabled, the creator SHALL be able to choose a custom RGB color or a catalog Color value. The surface SHALL show compact selectable color tiles for every active Color value in the Item's configured active Offering, independent of Listing Color selections. Each tile SHALL identify its color by name on hover. Catalog colors without usable RGB display metadata SHALL remain named but unavailable for selection. The background SHALL default to enabled. Preview background changes SHALL affect only the editor display and SHALL NOT modify artwork pixels or count as an edit to Apply.

#### Scenario: Creator disables the preview background
- **WHEN** the creator turns off the Edit preview background
- **THEN** transparent artwork is displayed over the checkerboard without an opaque color backdrop
- **AND** the chosen background color and image draft remain unchanged

#### Scenario: Creator enables the preview background
- **WHEN** the creator turns on the Edit preview background
- **THEN** the last chosen background color is displayed beneath transparent artwork
- **AND** the saved image and Apply state remain unaffected

#### Scenario: Creator previews a catalog Color before Listing selection
- **WHEN** the Item has an active configured Offering with Color values and the creator selects a value not selected for the Listing
- **THEN** the editor canvas shows the artwork over that catalog Color
- **AND** hovering the tile exposes its color name
- **AND** the source image, edit dirty state, and Apply result remain unaffected

#### Scenario: Creator enters a custom RGB display background
- **WHEN** the creator changes the red, green, or blue preview control while the background is enabled
- **THEN** the editor canvas shows the combined RGB color beneath transparent artwork
- **AND** the image pixels and saved result remain unchanged by the background selection

#### Scenario: Catalog Color has no usable display RGB value
- **WHEN** a catalog Color in the configured Offering has missing or invalid approximate RGB metadata
- **THEN** its named tile remains visible but disabled
- **AND** its tooltip explains that display RGB is unavailable

#### Scenario: Offering has no active Color values
- **WHEN** the Item has no active configured Offering or its Offering has no active Color values
- **THEN** the editor explains that no catalog colors are available
