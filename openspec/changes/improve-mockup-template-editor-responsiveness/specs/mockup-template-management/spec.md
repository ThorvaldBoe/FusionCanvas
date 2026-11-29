## ADDED Requirements

### Requirement: Template identity edits remain responsive during derived-state work
The focused Mockup Template editor SHALL apply template-name edits directly to the current draft without waiting for readiness or coverage work. Template-name changes SHALL NOT invalidate readiness or coverage results when none of their inputs have changed. Any pending derived-state work SHALL remain associated with the selected draft and SHALL NOT prevent safe editing elsewhere in the editor.

#### Scenario: Creator edits a template name while readiness is available
- **WHEN** the creator types or replaces the Mockup Template name
- **THEN** the entered text is reflected in the draft as it is edited
- **AND** the editor does not recompute readiness solely because the name changed
- **AND** existing readiness feedback remains available and accurate

#### Scenario: Creator edits a template name while dependent work is pending
- **WHEN** readiness or coverage work is pending and the creator edits the template name
- **THEN** the name edit remains responsive without waiting for that work
- **AND** completing the dependent work does not replace the newer name or apply to a different template draft
