## ADDED Requirements

### Requirement: Store Editor manages the default artwork contrast
FusionCanvas SHALL let the user choose and persist a Store-level default artwork contrast in the Store Editor. The default SHALL apply only when an Item first enters Design without a saved contrast; Design SHALL save the initialized value with that Item so later changes to the Store default do not alter existing designs. New Stores and Stores without a valid saved setting SHALL default to Dark on light. Archived Stores SHALL expose the setting read-only.

#### Scenario: User changes a Store's default contrast
- **WHEN** the user selects Light on dark as the default contrast for an editable Store and saves the Store
- **THEN** FusionCanvas persists the setting with that Store
- **AND** the setting remains selected when the Store Editor is reopened

#### Scenario: New design takes the current Store default
- **WHEN** an Item with no saved contrast first enters Design
- **THEN** FusionCanvas initializes and saves the Item's contrast from the current Store default
- **AND** subsequent changes to the Store default do not alter the Item's saved contrast

#### Scenario: New or legacy Store has no valid contrast default
- **WHEN** a Store is new or its saved default is absent or invalid
- **THEN** the Store Editor shows Dark on light as the default
- **AND** Design uses Dark on light when initializing an Item from that Store

#### Scenario: Archived Store setting is read-only
- **WHEN** the Store Editor displays an archived Store
- **THEN** the default artwork contrast is visible
- **AND** the user cannot change or save it
