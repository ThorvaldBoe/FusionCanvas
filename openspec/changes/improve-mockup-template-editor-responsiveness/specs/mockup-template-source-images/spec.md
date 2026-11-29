## ADDED Requirements

### Requirement: Color applicability edits remain responsive while readiness updates
The focused Mockup Template source-image editor SHALL apply Color applicability selections to the current draft immediately. Readiness feedback SHALL reflect the latest selection, and pending readiness work SHALL NOT block other safe editor interactions. A result calculated for an older draft state SHALL NOT replace feedback for a newer state.

#### Scenario: Creator changes Color applicability in a large Offering
- **WHEN** the creator selects or clears a Color applicability value in an Offering with many Color values or Variants
- **THEN** the checkbox and draft selection update immediately
- **AND** readiness feedback is updated from the latest selection
- **AND** any perceptible pending readiness work is indicated in the dependent feedback area
- **AND** the creator can continue editing other safe fields while that work is pending

#### Scenario: Readiness finishes after another applicability edit
- **WHEN** the creator changes Color applicability again before an earlier readiness calculation finishes
- **THEN** the editor presents the result for the latest draft state
- **AND** does not show an older result as current
