## ADDED Requirements

### Requirement: Design artwork editing is launched as Edit
FusionCanvas SHALL label the Design-stage color-removal entry action “Edit” and SHALL open a focused editor for the selected managed Design image. The editor SHALL retain the existing color-picking, tolerance, global-match preview, and warning behavior while also allowing placement and proportional scale changes to the visible artwork. The editor SHALL retain the main Design workspace context.

#### Scenario: Creator opens Edit for final Design artwork
- **WHEN** the creator activates Edit for an available final Design image
- **THEN** FusionCanvas opens the focused Edit window for that image
- **AND** the window shows the full image canvas, color-removal controls, and editable artwork bounds

#### Scenario: Edit is unavailable in a read-only Design context
- **WHEN** the creator views an available image belonging to a read-only Item
- **THEN** the Edit action is disabled with an explanation
- **AND** the focused editor does not open

### Requirement: Edit combines color removal and placement into one result
The creator SHALL be able to choose a global color and tolerance and adjust visible artwork bounds within one Edit session. Apply SHALL combine the selected global color removal and current bounds transform, preserve the source canvas dimensions, and create one managed result. The source asset and file SHALL remain available unchanged. Apply SHALL be enabled when at least one edit is valid and has changed the source result; it SHALL not require an additional destructive confirmation.

#### Scenario: Creator applies color removal and placement together
- **WHEN** the creator selects a removable color and moves or proportionally resizes the artwork bounds before activating Apply
- **THEN** FusionCanvas removes matching pixels and transforms the remaining artwork using the chosen bounds
- **AND** saves one result with the source canvas dimensions
- **AND** updates the Design slot to use the result while preserving the original image asset and file

#### Scenario: Creator applies only a placement change
- **WHEN** the creator moves or resizes the bounds without choosing a color and activates Apply
- **THEN** FusionCanvas saves one transformed managed result and updates the Design slot
- **AND** leaves the source image asset and file unchanged

#### Scenario: Creator applies only color removal
- **WHEN** the creator chooses a color and tolerance without changing the initial bounds and activates Apply
- **THEN** FusionCanvas saves one transparent managed result and updates the Design slot
- **AND** leaves the source image asset and file unchanged

#### Scenario: Creator cancels an Edit draft
- **WHEN** the creator chooses Cancel before Apply
- **THEN** FusionCanvas discards color and bounds changes
- **AND** leaves the source image, slot assignment, and workspace data unchanged

#### Scenario: Combined result cannot be saved
- **WHEN** rendering or workspace persistence fails during Apply
- **THEN** FusionCanvas removes newly staged managed output on a best-effort basis
- **AND** preserves the source asset, file, and prior slot assignment
- **AND** reports a recoverable error while retaining the draft for correction or retry

### Requirement: Edit is keyboard reachable and has complete interaction states
The Edit window SHALL provide meaningful accessible names and predictable keyboard focus for color selection, tolerance, the placement surface, Apply, and Cancel. It SHALL communicate loading, empty artwork, no color match, no remaining artwork, busy, successful apply, and recoverable error states. Cancel or dismissing an unchanged editor SHALL return focus to the invoking Design action. A changed draft SHALL be confirmed before dismissal; declining discard SHALL retain the draft and editor focus.

#### Scenario: Creator uses Edit without a pointer
- **WHEN** the creator navigates the Edit controls with the keyboard
- **THEN** color selection, tolerance, artwork movement and proportional resizing, Apply, and Cancel are reachable
- **AND** the active control and adjustment mode are announced accessibly

#### Scenario: Creator dismisses a changed Edit draft
- **WHEN** the creator attempts to close Edit after changing color or bounds
- **THEN** FusionCanvas asks whether to discard the draft
- **AND** choosing to keep editing retains the draft and returns focus to Edit
- **AND** choosing to discard closes Edit without persisting changes

### Requirement: Edit previews artwork on temporary background colors
The Edit surface SHALL allow the creator to choose a temporary display background using RGB controls. It SHALL also show compact selectable color tiles for the Item's selected Listing Colors from its active Offering. Each tile SHALL identify its color by name on hover. Catalog colors without usable RGB display metadata SHALL remain named but unavailable for selection. Preview background changes SHALL affect only the editor display and SHALL not modify artwork pixels or count as an edit to Apply.

#### Scenario: Creator previews a selected Listing Color
- **WHEN** the creator selects a Listing Color tile with usable RGB metadata
- **THEN** the editor canvas shows the artwork over that color
- **AND** hovering the tile exposes its color name
- **AND** the source image, edit dirty state, and Apply result remain unaffected

#### Scenario: Creator enters a custom RGB display background
- **WHEN** the creator changes the red, green, or blue preview control
- **THEN** the editor canvas shows the combined RGB color beneath transparent artwork
- **AND** the image pixels and saved result remain unchanged by the background selection

#### Scenario: Listing Color has no usable display RGB value
- **WHEN** a selected Listing Color has missing or invalid approximate RGB metadata
- **THEN** its named tile remains visible but disabled
- **AND** its tooltip explains that display RGB is unavailable
