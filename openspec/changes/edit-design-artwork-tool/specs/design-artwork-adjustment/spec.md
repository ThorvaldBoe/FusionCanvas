## MODIFIED Requirements

### Requirement: Visible artwork bounds are detected from PNG transparency
FusionCanvas SHALL identify the smallest pixel rectangle containing pixels whose alpha value is greater than zero. If the PNG has no transparent pixels, its visible artwork bounds SHALL cover the full canvas. If every pixel is transparent, FusionCanvas SHALL report that no visible artwork is available and SHALL not enable adjustment or Apply.

#### Scenario: PNG contains transparent margins
- **WHEN** the creator opens Edit for a PNG with transparent margins
- **THEN** a blue adjustment rectangle encloses all and only the outer extent of pixels with non-zero alpha
- **AND** the rectangle is distinct from the full image canvas boundary

#### Scenario: PNG has no transparent pixels
- **WHEN** the creator opens Edit for a fully opaque PNG
- **THEN** the blue adjustment rectangle initially covers the full canvas

#### Scenario: PNG is fully transparent
- **WHEN** the creator requests Edit for a fully transparent PNG
- **THEN** FusionCanvas explains that no visible artwork was found
- **AND** bounds adjustment and Apply remain unavailable

### Requirement: Artwork adjustments remain a reversible draft until Apply
The Edit surface SHALL display a blue rectangle around the detected visible artwork. The creator SHALL be able to move the artwork within the full image canvas and resize it using a handle while preserving its aspect ratio. The artwork may extend beyond the canvas during adjustment so it can be moved back before Apply. Adjustment SHALL retain the source canvas dimensions and SHALL NOT modify the managed source file until Apply succeeds.

#### Scenario: Creator moves artwork outside and back inside the canvas
- **WHEN** the creator moves the artwork partly beyond the canvas boundary and then moves it back before applying
- **THEN** the preview reflects both movements
- **AND** no pixels are discarded from the managed source image

#### Scenario: Creator resizes artwork proportionally
- **WHEN** the creator drags the adjustment resize handle
- **THEN** the artwork width and height change by the same scale factor
- **AND** the opposite corner remains the resize anchor

#### Scenario: Creator cancels an adjustment draft
- **WHEN** the creator chooses Cancel in Edit
- **THEN** the pending movement, scale, and color-removal settings are discarded
- **AND** the current slot image and related images remain unchanged

#### Scenario: Creator closes Edit with unapplied changes
- **WHEN** the creator attempts to close Edit while a color or bounds draft has changed
- **THEN** FusionCanvas asks whether to discard the unapplied edits
- **AND** choosing to keep editing returns focus to the Edit surface with the draft intact
- **AND** choosing to discard closes the editor without changing workspace data
