## ADDED Requirements

### Requirement: Large coverage plans remain navigable without blocking template editing
The focused Mockup Template editor SHALL make every requirement in a large coverage plan available for review and action while keeping the editor responsive. Coverage totals and per-requirement status SHALL remain accurate as the plan is displayed and scrolled.

#### Scenario: Creator opens a plan with hundreds of requirements
- **WHEN** the creator displays a coverage plan containing hundreds of requirements
- **THEN** the plan summary and visible requirements become available without waiting for all off-screen rows to be realized
- **AND** every requirement remains reachable by scrolling
- **AND** the coverage totals and each requirement's status remain accurate
- **AND** template-name and source-image metadata controls remain usable

#### Scenario: Creator acts on a requirement in a large plan
- **WHEN** the creator scrolls to and selects a requirement outside the initially visible rows
- **THEN** the requirement's existing image-assignment actions remain available
- **AND** the plan preserves the current selection and status as the creator scrolls
