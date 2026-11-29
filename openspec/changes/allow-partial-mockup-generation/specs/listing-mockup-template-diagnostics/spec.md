## MODIFIED Requirements

### Requirement: Listing explains why mockup template selection is empty
The Listing mockup tool SHALL present actionable diagnostics when no Template is safely usable for the current Item selection. Diagnostics SHALL distinguish an Offering with no active Templates from Templates that have no safely covered selected Colors, identify each affected Template by name, list current global readiness blockers, and summarize missing, ambiguous, or target-incompatible coverage for the Item's selected Colors. A Template with partial selected-Color coverage SHALL remain selectable and show its expected covered and uncovered Colors.

#### Scenario: No mockup Templates are configured
- **WHEN** an editable Item has an active Offering and selected Colors but that Offering has no active Mockup Templates
- **THEN** the Listing tool keeps mockup generation unavailable
- **AND** explains that no Mockup Templates are configured for the Offering
- **AND** directs the creator to Store settings to add one

#### Scenario: Configured Templates cover none of the selected Colors
- **WHEN** an editable Item has an active Offering and selected Colors but every active Template has zero safely covered selected Colors
- **THEN** the Listing tool keeps generation unavailable
- **AND** shows each affected Template name with its global readiness blockers and per-selected-Color coverage reasons
- **AND** directs the creator to Store settings to resolve source coverage or target compatibility

#### Scenario: A configured Template partially covers the selected Colors
- **WHEN** an editable Item has an active Offering and an active Template safely covers some but not all selected Colors
- **THEN** the Template remains available for selection
- **AND** the Listing tool shows the covered count, uncovered Color names, and their missing, ambiguous, or compatibility reasons before Apply
- **AND** global Draft status is distinguished from request-specific usability

#### Scenario: A Template becomes fully usable for the selected Colors
- **WHEN** current coverage shows every selected Color is safely covered after the Listing tool reloads
- **THEN** the Template is presented as fully usable for this Item
- **AND** its current selected-Color diagnostics no longer describe a coverage gap

#### Scenario: Readiness diagnostics are unavailable
- **WHEN** Template eligibility cannot be loaded because the Offering or workspace context is invalid
- **THEN** the tool shows the returned error or a concise recovery message
- **AND** does not claim that no Templates are configured

### Requirement: Listing readiness diagnostics remain presentation-only
The Listing diagnostics SHALL reuse the authoritative Mockup Template readiness and source-resolution results and SHALL NOT change persistence, Offering-wide readiness rules, or source-image matching. Request-specific availability SHALL apply only to the current Item's selected Colors. Diagnostics SHALL remain available to keyboard and assistive-technology users through ordinary text and controls.

#### Scenario: Request-specific diagnostics do not weaken source resolution
- **WHEN** an active Template has missing or ambiguous coverage for one or more selected Colors
- **THEN** those Colors remain unavailable for generation
- **AND** only selected Colors with compatible Variants that each resolve to exactly one complete source image are reported as covered
- **AND** the displayed diagnostics reflect the same resolver used by generation
