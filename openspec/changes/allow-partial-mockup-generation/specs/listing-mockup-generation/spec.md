## MODIFIED Requirements

### Requirement: Listing-stage mockup tool presents applicable local templates
FusionCanvas SHALL present a Listing-stage mockup tool for an Item with an active Offering, showing active local Mockup Templates belonging to that Offering together with request-specific coverage for the Item's selected Colors and available Design files. Fully usable and partially usable Templates SHALL be selectable; Templates with no safely generatable selected Color SHALL remain unavailable with diagnostics. The tool SHALL keep the existing Listing-stage read-only policy for protected Items.

#### Scenario: Listing has an applicable fully covered template
- **WHEN** the creator opens Listing for an editable Item with an active Offering, selected Colors, Design PNGs, and an active Template that covers every selected Color
- **THEN** the tool shows that Template as fully usable for this Item
- **AND** shows the Apply mockup template action and existing generated mockups

#### Scenario: Listing has a partially covered template
- **WHEN** the creator opens Listing for an editable Item and an active Template covers at least one but not all selected Colors
- **THEN** the Template remains selectable for generation
- **AND** the tool shows the count of covered selected Colors and identifies uncovered Colors with their reasons before Apply
- **AND** the tool keeps detailed Template repair in Store settings

#### Scenario: Listing cannot yet generate a mockup
- **WHEN** the Item has no Offering, no selected Color, no active Template, or no safely covered selected Color for any active Template
- **THEN** the tool shows the specific blocked reason and keeps generation unavailable
- **AND** does not fabricate a Template or output

#### Scenario: Listing is protected
- **WHEN** the Item is Published, Rejected, archived, or otherwise read-only
- **THEN** the tool shows existing outputs read-only and disables template selection and application

### Requirement: Applying a template composes one output per applicable design color
When the creator applies a fully or partially usable Template, FusionCanvas SHALL re-evaluate the current Item selection against the current Template revision, choose the source image whose active applicability covers the selected Item Color's target-compatible Variants, and compose only when every compatible Variant for that Color resolves to exactly one complete source image and all such Variants resolve to the same source image. FusionCanvas SHALL create one output for each successfully processed selected Color and SHALL preserve independently successful outputs when another Color cannot be processed.

#### Scenario: Creator applies a complete template
- **WHEN** every selected Color has a readable Design PNG and all compatible Variants resolve to one applicable source image with valid mapping
- **THEN** FusionCanvas composes and stores one mockup output for each design/color combination using the selected Template revision
- **AND** the Listing stage refreshes to show the new outputs

#### Scenario: A selected Color has missing template coverage
- **WHEN** a selected Color has no applicable source image for one or more compatible Variants
- **THEN** FusionCanvas reports the Color and missing coverage
- **AND** does not create an output for that Color
- **AND** continues processing other selected Colors
- **AND** retains any independently successful outputs from the same apply operation

#### Scenario: A selected Color has ambiguous template coverage
- **WHEN** a selected Color has more than one matching complete source image for one or more compatible Variants
- **THEN** FusionCanvas reports the Color and conflicting applicability
- **AND** does not create an output for that Color or choose an arbitrary source image
- **AND** continues processing other selected Colors

#### Scenario: A selected Color has no compatible target Variant
- **WHEN** the selected Color has no active Variant compatible with the Template's target Design Area
- **THEN** FusionCanvas reports the target incompatibility
- **AND** does not create an output for that Color
- **AND** continues processing other selected Colors

#### Scenario: Mapping or source input is invalid
- **WHEN** a source image is missing, a Design PNG cannot be read, or the saved mapping is outside the source image bounds
- **THEN** FusionCanvas reports a recoverable per-output failure and leaves existing generated mockups unchanged
- **AND** continues processing other selected Colors when possible

#### Scenario: No selected Color is currently generatable
- **WHEN** current state is re-evaluated and no selected Color has complete exact-one source coverage
- **THEN** FusionCanvas rejects generation with the current per-Color diagnostics
- **AND** preserves all existing generated mockups
