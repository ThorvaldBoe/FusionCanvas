## ADDED Requirements

### Requirement: Update discovery does not block the workspace
FusionCanvas SHALL check the configured stable Windows update source in the background after the primary workspace is available, SHALL compare releases using canonical product versions, and SHALL keep the current application usable when the source is unavailable.

#### Scenario: A newer release is available
- **WHEN** the background check receives valid metadata with a product version newer than the running version
- **THEN** the application exposes an `Update available` action in the main shell
- **AND** the current workspace remains usable while the check completes

#### Scenario: No newer release is available
- **WHEN** the check succeeds and the advertised version is equal to or older than the running version
- **THEN** the main-shell update action is hidden
- **AND** the About/settings surface reports that FusionCanvas is up to date when the user manually checks

#### Scenario: Update discovery cannot complete
- **WHEN** the network, source, manifest, or version comparison cannot be used
- **THEN** the application remains usable
- **AND** the main shell does not claim that an update is available
- **AND** the About/settings surface exposes a retryable, actionable failure state

### Requirement: Development builds identify themselves and cannot install releases
FusionCanvas SHALL identify builds that were not explicitly configured for release distribution as development builds, SHALL preserve their repository-derived product version, and SHALL allow release discovery while preventing update download and installer handoff. Only a build explicitly configured by the tagged-release workflow SHALL enable update installation.

#### Scenario: Contributor inspects a local build
- **WHEN** a contributor opens the About surface in a local or candidate build
- **THEN** the surface identifies the application as a development build
- **AND** it continues to show the product version derived from the source commit

#### Scenario: A release is available to a development build
- **WHEN** update discovery finds a newer compatible release in a development build
- **THEN** the app may report that release is available for an installed build
- **AND** download and install actions are unavailable
- **AND** the update service refuses download or installer handoff requests from that build

#### Scenario: Tagged release build checks for updates
- **WHEN** the tagged-release workflow builds the distributable application
- **THEN** it explicitly enables update installation for that build
- **AND** ordinary local and candidate builds remain development builds by default

### Requirement: Update controls remain compact and explicit
The application SHALL keep update discovery out of the permanent workspace footprint until an update exists, SHALL place the visible `Update available` action in the global utility rail above Settings, and SHALL expose a manual check in About/settings.

#### Scenario: User sees the available update action
- **WHEN** a newer compatible release has been discovered
- **THEN** the user can activate a compact button labeled `Update available`
- **AND** the button has an accessible name and does not obscure navigation or the active work surface
- **AND** workspace-scoped actions remain outside the global utility rail

#### Scenario: User manually checks for updates
- **WHEN** the user activates the About/settings update check
- **THEN** the surface shows an explicit checking state followed by up-to-date, available, or actionable failure state
- **AND** the user can retry after a recoverable failure

#### Scenario: User starts an update from the utility rail
- **WHEN** an installer-capable release build has discovered a compatible update and the user activates the utility-rail action
- **THEN** FusionCanvas asks whether to download and install the identified version
- **WHEN** the user confirms
- **THEN** the About/settings update surface shows download progress and any recoverable failure
- **AND** FusionCanvas verifies the installer before applying it and shuts down for installation
- **WHEN** the user cancels the confirmation
- **THEN** FusionCanvas remains open and no installer download begins

#### Scenario: Development build opens update details
- **WHEN** a development build has discovered a compatible update and the user activates the utility-rail action
- **THEN** FusionCanvas opens About/settings and explains that installation requires an installed release build
- **AND** no installer download or handoff is attempted

### Requirement: Installer downloads are verified before handoff
FusionCanvas SHALL download the candidate installer only after explicit user action, SHALL require HTTPS and a supported release source, SHALL verify the downloaded bytes against the manifest SHA-256 digest, and SHALL not launch an installer when verification fails.

#### Scenario: User downloads a verified update
- **WHEN** the user activates the update action and the installer download completes
- **AND** the SHA-256 digest matches the manifest
- **THEN** the application presents the update as ready to install
- **AND** it identifies that FusionCanvas will close and restart through the existing installer

#### Scenario: Download or verification fails
- **WHEN** the download is cancelled, interrupted, too large, unavailable, or has a digest mismatch
- **THEN** the application does not launch the installer
- **AND** it reports an actionable failure with retry or cancellation
- **AND** the existing installation remains unchanged

#### Scenario: User cancels an active installer download
- **WHEN** installer bytes are actively downloading in the About/settings update surface
- **THEN** the surface shows a clearly labeled, enabled `Cancel` action
- **WHEN** the user activates `Cancel`
- **THEN** the download stops and any partial installer file is removed
- **AND** the surface returns to the retryable available-update state

### Requirement: Applying an update preserves user control and data
The update flow SHALL require an explicit final install action, SHALL flush pending application settings before handing off to the NSIS installer, SHALL close FusionCanvas before installer launch, and SHALL rely on the installer contract to preserve `%LOCALAPPDATA%\FusionCanvas` user data.

#### Scenario: User confirms installation
- **WHEN** a verified installer is ready and the user confirms installation
- **THEN** FusionCanvas flushes pending settings, launches the verified NSIS installer, and requests application shutdown
- **AND** the installer can replace application files without the running application holding them open

#### Scenario: User cancels before installation
- **WHEN** the user cancels from the ready-to-install state
- **THEN** FusionCanvas remains open and usable
- **AND** the downloaded installer is not applied automatically

#### Scenario: Update is unavailable on the current runtime
- **WHEN** the application is not running on supported Windows installer mode or the release does not provide a compatible asset
- **THEN** the update action is not offered as an installable update
- **AND** the About/settings surface explains that no compatible update is available
