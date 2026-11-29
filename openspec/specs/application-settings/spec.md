# Application Settings

## Purpose

Defines the user-facing application-wide Settings surface and the local preference behavior that spans workspaces, such as application appearance.
## Requirements
### Requirement: Settings uses a focused sectioned surface
FusionCanvas SHALL present application-wide preferences in a focused Settings window with a persistent section rail on the left and the selected section content on the right.

#### Scenario: User opens Settings
- **WHEN** the user activates the Settings button in the main shell
- **THEN** FusionCanvas opens one Settings window without replacing or clearing the current main-window context
- **AND** the `General` section is selected and its pane is visible

#### Scenario: User navigates settings sections
- **WHEN** the user selects `Workspace` in the vertically stacked section rail
- **THEN** the Workspace pane replaces the General pane in the content region
- **AND** the selected section remains visibly and programmatically identified

#### Scenario: User reopens Settings
- **WHEN** the user closes Settings and opens it again
- **THEN** the `General` section is selected for the new Settings session

#### Scenario: User operates Settings with a keyboard
- **WHEN** keyboard focus enters the Settings window
- **THEN** the section rail, the active section controls, and the window dismissal action are reachable in a predictable tab order
- **AND** closing the window returns focus to the Settings button when it remains available

### Requirement: General settings control application appearance
FusionCanvas SHALL provide a `Dark mode` toggle in the General section that selects an application-wide Light or Dark appearance and applies changes immediately.

#### Scenario: No appearance preference has been saved
- **WHEN** FusionCanvas starts without a saved appearance preference
- **THEN** the application uses the Light appearance
- **AND** the `Dark mode` toggle is off

#### Scenario: User enables Dark mode
- **WHEN** the user switches `Dark mode` on
- **THEN** the Settings window, main window, and every other open FusionCanvas window immediately use the Dark appearance
- **AND** windows opened later in the same session use the Dark appearance

#### Scenario: User disables Dark mode
- **WHEN** the user switches `Dark mode` off
- **THEN** all open FusionCanvas windows immediately use the Light appearance
- **AND** windows opened later in the same session use the Light appearance

#### Scenario: User closes Settings after changing appearance
- **WHEN** the user changes `Dark mode` and closes Settings
- **THEN** the selected appearance remains active without a separate Save or Apply action
- **AND** FusionCanvas does not show an unsaved-changes prompt

#### Scenario: User changes appearance repeatedly
- **WHEN** the user changes `Dark mode` repeatedly before an earlier preference write completes
- **THEN** the application appearance follows the most recent toggle state
- **AND** the most recent toggle state is the value retained for the next application start

### Requirement: Appearance preference persists locally
FusionCanvas SHALL persist the selected appearance as an application-wide local preference that is independent of workspace data, while preserving readable appearance and AI settings when optional window-layout fields are absent or invalid.

#### Scenario: Saved Dark preference survives restart
- **WHEN** the user enables Dark mode, closes FusionCanvas, and starts it again
- **THEN** FusionCanvas loads the Dark appearance before presenting the main window
- **AND** the `Dark mode` toggle is on when Settings opens

#### Scenario: User switches active workspace
- **WHEN** the selected appearance is Dark and the active workspace changes
- **THEN** the selected appearance remains Dark
- **AND** no workspace record is changed to store the appearance preference

#### Scenario: Saved preference cannot be read
- **WHEN** the local settings file is missing, invalid, or unreadable at startup
- **THEN** FusionCanvas starts with the Light appearance and existing main-window defaults
- **AND** the user can select and save an appearance preference during the session

#### Scenario: Optional layout cannot be read
- **WHEN** the settings document has a readable appearance preference but its optional window-layout section is missing, malformed, or invalid
- **THEN** FusionCanvas preserves the readable appearance and AI settings
- **AND** it uses the existing main-window and splitter defaults

#### Scenario: Preference cannot be saved
- **WHEN** the user changes `Dark mode` and the local preference cannot be written
- **THEN** FusionCanvas keeps the selected appearance for the current session
- **AND** the General pane reports that the preference could not be saved and may not survive restart

### Requirement: Application themes remain visually coherent
FusionCanvas SHALL use shared semantic Light and Dark resources so current application surfaces present one coherent appearance with readable primary, secondary, accent, selection, warning, and destructive states.

#### Scenario: User changes appearance with multiple windows open
- **WHEN** the main window, Settings, and another FusionCanvas window are open and the user changes `Dark mode`
- **THEN** backgrounds, surfaces, borders, text, controls, selections, and status treatments in each window resolve from the selected appearance
- **AND** no open window remains styled as the previous appearance

#### Scenario: User reviews functional color states
- **WHEN** the selected appearance changes while warning, destructive, selected, disabled, or accent content is visible
- **THEN** those states remain distinguishable and their text remains readable in the selected appearance

### Requirement: Settings exposes an About section with version and diagnostics
FusionCanvas SHALL include an About section in the Settings window that displays the product version and exposes a copyable diagnostic block.

#### Scenario: User selects the About section
- **WHEN** the user opens Settings and selects `About` in the section rail
- **THEN** the About pane replaces the previous pane in the content region

### Requirement: Additional AI parameters are understandable

The AI settings profile editor SHALL present each supported additional parameter with a visible human-readable label and concise explanatory text, while preserving capability-based visibility and the existing bound value.

#### Scenario: Supported parameters are displayed with guidance

- **GIVEN** the selected model supports one or more additional parameters
- **WHEN** the user expands Additional parameters
- **THEN** each supported parameter is shown in a clearly labeled, consistently arranged field
- **AND** each field includes concise guidance describing its effect or expected input
- **AND** unsupported parameters remain hidden

#### Scenario: Parameter editing behavior is unchanged

- **GIVEN** a visible additional parameter field
- **WHEN** the user edits its value
- **THEN** the same existing profile property is updated
- **AND** capability gating, validation, persistence, and provider serialization remain unchanged

### Requirement: Per-window geometry persists locally with backward compatibility

FusionCanvas SHALL persist per-window geometry as an optional section of the versioned local application-settings document, keyed by a stable window identity, while preserving readable appearance, AI, and main-window layout settings when the section is absent, malformed, or partially invalid.

#### Scenario: Settings document without a per-window geometry section loads cleanly
- **WHEN** FusionCanvas loads a settings document written by a version that persisted only the main window layout section
- **THEN** the main window layout is restored from that section
- **AND** every secondary window uses its default placement
- **AND** appearance and AI settings remain readable and usable

#### Scenario: A single per-window geometry entry is invalid
- **WHEN** the per-window geometry section contains one malformed or out-of-range entry alongside valid entries
- **THEN** FusionCanvas discards only the invalid entry
- **AND** preserves the remaining geometry entries, the main window layout, and the rest of the readable settings

### Requirement: Selected store preference persists locally
FusionCanvas SHALL persist the identity of the most recently selected active store in the local application-settings document, independently of workspace data.

#### Scenario: Selected store survives restart
- **WHEN** the user selects an active store in the current workspace, quits FusionCanvas, and starts it again
- **THEN** FusionCanvas restores that store as the selected store when the store still belongs to the active workspace and remains active

#### Scenario: Missing or stale selected store falls back safely
- **WHEN** the saved selected store ID is missing, malformed, archived, deleted, or belongs to another workspace
- **THEN** FusionCanvas ignores that ID
- **AND** the existing first-active-store fallback behavior is used

#### Scenario: Existing settings remain backward compatible
- **WHEN** FusionCanvas loads a settings document written without a selected store preference
- **THEN** the document loads successfully
- **AND** all existing readable settings remain available

### Requirement: Settings exposes terms acknowledgement state
FusionCanvas SHALL expose app-wide terms acknowledgement status from Settings without duplicating the mandatory startup acceptance workflow.

#### Scenario: Settings shows accepted acknowledgement state
- **WHEN** the user opens the terms or legal section in Settings with a current acknowledgement record
- **THEN** the section displays the accepted FusionCanvas terms version, acknowledgement-policy version, and UTC timestamp
- **AND** it provides links or commands to review the FusionCanvas, Printify, and Shopify policy documents

#### Scenario: Settings shows missing or stale acknowledgement state
- **WHEN** the user opens the terms or legal section in Settings with no current acknowledgement record
- **THEN** the section explains that acknowledgement is required before normal workspace use
- **AND** it provides a command to open the mandatory consent surface

#### Scenario: Settings does not create a second acceptance path
- **WHEN** the user reviews terms from Settings
- **THEN** Settings does not independently persist a different acknowledgement record
- **AND** the consent capability remains the single owner of acceptance validation and persistence

### Requirement: AI Settings exposes focused Artwork model configuration
FusionCanvas SHALL add an Artwork profile to the existing AI Settings pane with a searchable image-model selector and concise readiness guidance. Artwork configuration SHALL remain visible independently of Advanced text-purpose profiles, SHALL not offer Use General inheritance, and SHALL leave provider-specific quality or sampling controls at provider defaults in this module.

#### Scenario: User opens AI Settings with image models available
- **WHEN** a readable credential and image catalog are available
- **THEN** AI Settings shows the Artwork model selector and current readiness
- **AND** selecting a compatible image model persists the Artwork preference

#### Scenario: Artwork is not configured
- **WHEN** no Artwork model has been selected
- **THEN** the pane reports Artwork as incomplete
- **AND** existing General and text-purpose readiness remain independently usable

#### Scenario: Privacy policy changes
- **WHEN** the user changes the global ZDR setting
- **THEN** the Artwork selector and readiness re-evaluate against the matching image catalog and endpoint eligibility
- **AND** an incompatible saved selection is retained but marked unavailable

#### Scenario: User operates Artwork settings by keyboard
- **WHEN** keyboard focus reaches the Artwork configuration
- **THEN** search, selection, refresh, status, and dismissal remain reachable in a predictable order

### Requirement: AI settings make model and provider routing transparent
The focused AI Settings section SHALL present model selection separately from routing selection and SHALL explain the consequences of Automatic, Specific provider, and Exact endpoint routing.

#### Scenario: User reviews Automatic routing
- **WHEN** a profile uses Automatic routing
- **THEN** the surface identifies that OpenRouter may select different providers and use fallback endpoints
- **AND** the current model remains visible

#### Scenario: User reviews a specific provider route
- **WHEN** a profile uses Specific provider routing
- **THEN** the surface identifies the selected provider and explains whether endpoint variants remain eligible
- **AND** it does not imply that every endpoint from that provider has identical capabilities

#### Scenario: User reviews an exact endpoint route
- **WHEN** a profile uses Exact endpoint routing
- **THEN** the surface identifies the exact endpoint, its reported capabilities, and that a request will fail rather than silently fall back

### Requirement: AI endpoint selection supports progressive disclosure and safe interaction
The AI Settings surface SHALL keep routine model selection compact while making endpoint details, stale metadata, incompatibilities, refresh, and route changes discoverable and keyboard accessible.

#### Scenario: User opens endpoint routing details
- **WHEN** the user expands routing details for a selected profile
- **THEN** the endpoint selector and capability summary appear in the profile editor
- **AND** focus and tab order remain predictable

#### Scenario: Endpoint data is unavailable
- **WHEN** endpoint metadata cannot be loaded and no cached endpoint data exists
- **THEN** the surface explains why endpoint selection is unavailable
- **AND** keeps model selection and the refresh action available when applicable

#### Scenario: Route change makes a profile unavailable
- **WHEN** the user selects a provider or endpoint that does not satisfy the active privacy or capability constraints
- **THEN** the profile shows the blocking reason
- **AND** generation remains disabled until the user selects a compatible route or changes the relevant explicit setting

#### Scenario: User changes a route and closes Settings
- **WHEN** a route change has not yet been persisted and the user attempts to close Settings
- **THEN** the existing AI-settings persistence or discard behavior applies consistently
- **AND** declining discard keeps the selected route and focus available for review

### Requirement: Workspace diagnostics identify their data scope
FusionCanvas SHALL present workspace-specific diagnostics as a clearly labeled section of the application Settings window and SHALL identify the active workspace whose diagnostics are being viewed or changed.

#### Scenario: User opens diagnostics with an active workspace
- **WHEN** the user opens Workspace Diagnostics in Settings and an active workspace exists
- **THEN** the section identifies the active workspace by name
- **AND** telemetry controls and records apply only to that workspace

#### Scenario: Active workspace changes while diagnostics are open
- **WHEN** the active workspace changes while Settings remains open on Workspace Diagnostics
- **THEN** the section updates its workspace identity and loads the newly active workspace's diagnostic settings
- **AND** it does not display or modify telemetry from the previous workspace as if it belonged to the new one

#### Scenario: No active workspace exists
- **WHEN** the user opens Workspace Diagnostics without an active workspace
- **THEN** the section identifies that no workspace is selected
- **AND** workspace-specific diagnostic controls remain unavailable until a workspace is selected

### Requirement: Application Settings sections distinguish global preferences from scoped diagnostics
FusionCanvas SHALL present one application-wide Settings window with navigable sections for application preferences and information, and SHALL label Workspace Diagnostics as scoped to the active workspace.

#### Scenario: User navigates application Settings sections
- **WHEN** the user selects a Settings section
- **THEN** the selected section replaces the previous content in the same Settings window
- **AND** the section's title and scope make clear whether it controls app-wide preferences or active-workspace diagnostics
