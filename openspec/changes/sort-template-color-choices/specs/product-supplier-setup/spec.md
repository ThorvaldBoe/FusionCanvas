## ADDED Requirements

### Requirement: Mockup Template color choices have a predictable order
The focused Mockup Template editor SHALL show selected color choices before unselected color choices. Within each group, choices SHALL be ordered alphabetically by their visible labels, without regard to the source catalog order. The ordering SHALL update when selection or search text changes.

#### Scenario: User opens the color selector with no selected colors
- **WHEN** the Mockup Template editor shows available colors and none are selected
- **THEN** all color choices appear in alphabetical order by visible label

#### Scenario: User opens the color selector with selected colors
- **WHEN** one or more colors are selected in the Mockup Template editor
- **THEN** selected colors appear first in alphabetical order
- **AND** unselected colors follow in alphabetical order

#### Scenario: User changes selection while viewing color choices
- **WHEN** the user selects or clears a color
- **THEN** the selected and unselected groups reorder immediately while preserving alphabetical order within each group

#### Scenario: User searches color choices
- **WHEN** the user enters or clears search text
- **THEN** matching choices retain selected-first alphabetical ordering
- **AND** selection remains unchanged for choices hidden by the search
