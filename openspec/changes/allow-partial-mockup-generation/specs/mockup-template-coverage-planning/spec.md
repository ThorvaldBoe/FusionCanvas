## ADDED Requirements

### Requirement: Generation coverage is evaluated for the current Item selection
FusionCanvas SHALL preserve Offering-wide Mockup Template readiness as the measure of complete coverage across every active Variant compatible with the target Design Area. Separately, FusionCanvas SHALL derive generation availability for the current Item from its selected Colors and the Variants compatible with the Template's target Design Area. A selected Color is covered only when it has at least one compatible active Variant, every such Variant resolves to exactly one complete active source image using the authoritative source-image resolver, and all of those Variants resolve to the same source image.

#### Scenario: A globally complete Template covers the Item selection
- **WHEN** every selected Item Color has compatible target Variants and each Variant resolves to exactly one complete source image
- **THEN** the Template is reported as fully usable for that Item
- **AND** its Offering-wide readiness remains Ready for use only if every active target-compatible Offering Variant also resolves exactly once

#### Scenario: A globally incomplete Template covers some selected Colors
- **WHEN** one or more but not all selected Item Colors have compatible target Variants that each resolve to exactly one complete source image
- **THEN** the Template is reported as partially usable for that Item
- **AND** the uncovered selected Colors and their missing, ambiguous, or compatibility reasons are identified
- **AND** the Template's Offering-wide readiness remains Draft while any active target-compatible Variant lacks exactly one complete source image

#### Scenario: No selected Color is safely covered
- **WHEN** none of the selected Item Colors has at least one compatible target Variant whose every Variant resolves to exactly one complete source image
- **THEN** the Template is unavailable for generation for that Item
- **AND** diagnostics identify why each selected Color is uncovered

#### Scenario: A Color has no Variant compatible with the target Design Area
- **WHEN** a selected active Color has no active Variant compatible with the Template's target Design Area
- **THEN** the Color is reported as uncovered due to target incompatibility
- **AND** it is not treated as resolved by an unrelated Variant or source image

#### Scenario: A compatible Variant has ambiguous source applicability
- **WHEN** a Variant for a selected Color matches more than one complete source image
- **THEN** that Color is not reported as covered
- **AND** the matching images are identified for applicability correction
- **AND** no arbitrary matching image is selected

#### Scenario: Coverage changes after the Listing summary is loaded
- **WHEN** source-image applicability, Template revision, target compatibility, or selected Colors change before generation
- **THEN** the generation request re-evaluates current state through the authoritative resolver
- **AND** does not rely on stale request-coverage results to produce an output
