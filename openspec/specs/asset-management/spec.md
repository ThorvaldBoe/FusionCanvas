# Asset Management

## Purpose

Defines user-facing import of existing files into managed workspace storage, attachment to listing, niche, group, or store context, purpose labeling, per-context asset visibility, missing-file presentation, confirmed removal, and atomic persistence for asset operations.
## Requirements
### Requirement: Asset import copies files into managed workspace storage
FusionCanvas SHALL allow a user to import an existing local file as an asset by copying it into managed workspace storage through the workspace file storage boundary, creating the asset record and one context link as a single atomic operation, and treating the managed copy as the authoritative file after import.

#### Scenario: User imports a file to a listing
- **WHEN** the user chooses a supported local file and confirms import for an active listing
- **THEN** FusionCanvas copies the file into managed workspace storage
- **AND** creates a store-owned asset record with a workspace-relative reference, the original file name, and the original source path preserved as metadata
- **AND** links the asset to that listing in the same persisted snapshot
- **AND** subsequent asset views use the managed workspace copy, not the original source path

#### Scenario: File type is not supported
- **WHEN** the user selects a file whose extension is outside the supported creative asset set
- **THEN** FusionCanvas blocks the import before copying
- **AND** explains that the file type is not supported
- **AND** leaves persisted workspace state unchanged

#### Scenario: Source file is unavailable
- **WHEN** the chosen source file no longer exists or cannot be read
- **THEN** FusionCanvas reports a recoverable error
- **AND** creates no asset record, link, or managed copy

#### Scenario: Persistence fails after the copy
- **WHEN** the managed copy succeeds but the workspace snapshot cannot be saved
- **THEN** FusionCanvas removes the newly copied managed file on a best-effort basis
- **AND** reports a recoverable error
- **AND** leaves the last confirmed persisted state intact

#### Scenario: User imports the same file twice
- **WHEN** the user imports a source file that was already imported
- **THEN** FusionCanvas creates a second independent asset with its own managed copy
- **AND** does not deduplicate, merge, or warn about the earlier import

### Requirement: Assets attach to one active workspace context
FusionCanvas SHALL attach each imported asset to exactly one context: a listing, niche, group, or store in the active workspace, and SHALL validate that the target exists, belongs to the asset's store, and is active including its ancestor chain before import.

#### Scenario: User imports reference material to a broader context
- **WHEN** the user imports a file for an active niche, group, or store
- **THEN** FusionCanvas creates the asset owned by that store and links it to the chosen context

#### Scenario: Target context is archived or unavailable
- **WHEN** the requested target is archived, missing, or hidden by an archived ancestor
- **THEN** FusionCanvas blocks the import with actionable guidance
- **AND** creates no asset record, link, or managed copy

### Requirement: Assets carry an explicit purpose label
FusionCanvas SHALL label every imported asset with a purpose using the domain asset kinds, SHALL pre-select a purpose derived from the file extension during import, and SHALL allow the user to change an asset's purpose afterwards as its own persisted operation.

#### Scenario: Import pre-selects purpose from extension
- **WHEN** the user chooses a file in the import flow
- **THEN** FusionCanvas pre-selects the matching asset kind for known creative extensions
- **AND** falls back to an unknown or other kind when the extension has no known mapping
- **AND** lets the user confirm or change the purpose before completing the import

#### Scenario: User relabels an asset
- **WHEN** the user changes an asset's purpose in the asset surface
- **THEN** FusionCanvas persists the new purpose and updated timestamp atomically
- **AND** preserves the asset's file reference, context link, and remaining metadata

### Requirement: Context assets are visible from the relevant work
FusionCanvas SHALL provide a focused asset surface for a selected listing, niche, group, or store that lists the assets linked to that context with their names, purposes, file state, and compact previews when the managed file is a supported image, and SHALL list every store-owned asset, including unlinked assets, in the store-level view.

#### Scenario: User reviews listing assets
- **WHEN** the user opens the asset surface for a listing
- **THEN** FusionCanvas shows the assets linked to that listing with purpose labels and managed file names
- **AND** the managed workspace copy is the reference used for file state

#### Scenario: Store view shows all store assets
- **WHEN** the user opens the asset surface for a store
- **THEN** FusionCanvas lists every asset owned by that store
- **AND** labels each asset with its linked context or an unlinked indicator

#### Scenario: Context has no assets
- **WHEN** the user opens the asset surface for a context with no linked assets
- **THEN** FusionCanvas shows an empty state that explains assets can be imported
- **AND** keeps the import action available

#### Scenario: Existing image assets show thumbnails
- **WHEN** the asset surface lists an asset whose managed workspace file exists and has a supported image extension
- **THEN** FusionCanvas shows a compact thumbnail from the managed workspace copy
- **AND** keeps the asset name, purpose, context, and file state visible

#### Scenario: User opens an enlarged asset preview
- **WHEN** the user activates an available asset thumbnail
- **THEN** FusionCanvas opens a larger in-app preview of the managed workspace copy
- **AND** closing the preview leaves the asset record, selection, and list unchanged

#### Scenario: Preview is unavailable
- **WHEN** an asset is missing, unreadable, or not an image
- **THEN** FusionCanvas does not show a broken thumbnail or attempt external repair
- **AND** keeps the existing metadata and asset actions available

### Requirement: Asset collection is a thumbnail-first virtualized list
FusionCanvas SHALL present assets in the focused Assets window as a vertically scrolling, one-column list that virtualizes off-screen rows, with each row keeping the thumbnail preview, asset name and managed file name, purpose editor, missing-file and context state, and removal action together. The list SHALL preserve the current asset order and SHALL NOT add search or sorting as part of this behavior.

#### Scenario: User reviews a large asset collection
- **WHEN** the Assets window displays a collection larger than its visible viewport
- **THEN** the window shows the collection as one-column thumbnail-first rows
- **AND** off-screen rows are not realized as row controls until scrolling brings them into the viewport

#### Scenario: User interacts with an asset row
- **WHEN** the user previews an asset, changes its purpose, or requests its removal while the list is scrolled
- **THEN** the corresponding row retains its thumbnail and asset metadata alongside its purpose and removal controls
- **AND** the existing preview, persistence, and removal-confirmation behavior remains in effect

#### Scenario: Asset details exceed available row width
- **WHEN** an asset name, managed file name, missing state, or context label does not fit in the visible row
- **THEN** the visible text is trimmed without removing its full accessible name or tooltip

#### Scenario: User scrolls after removing an asset
- **WHEN** the user confirms removal of an asset in the virtualized list
- **THEN** the collection removes that row and continues to show the remaining assets in their existing order
- **AND** when no assets remain, the existing empty state and import action are available

### Requirement: Missing managed files are detected and presented
FusionCanvas SHALL detect when a listed asset's managed workspace file no longer exists and SHALL present that asset with a distinct missing state without attempting repair or relinking.

#### Scenario: Managed file is missing
- **WHEN** an asset's workspace-relative reference does not resolve to an existing managed file
- **THEN** the asset surface marks the asset as missing
- **AND** keeps its purpose and context information visible
- **AND** keeps removal available

#### Scenario: No automatic repair occurs
- **WHEN** a missing asset is displayed
- **THEN** FusionCanvas does not prompt for relinking, does not search for the file, and does not modify the asset record as part of displaying it

### Requirement: Asset removal is confirmed and complete
FusionCanvas SHALL permanently remove an asset only after explicit confirmation, removing the asset record and its context links atomically and deleting the managed workspace file after the persisted removal succeeds, while cancellation SHALL leave all state unchanged.

#### Scenario: User confirms removal
- **WHEN** the user confirms removal of an asset
- **THEN** FusionCanvas removes the asset record and its links in one persisted operation
- **AND** deletes the managed workspace file on a best-effort basis after the save succeeds
- **AND** updates the asset surface selection to a remaining asset or the empty state

#### Scenario: User cancels removal
- **WHEN** the user cancels the removal confirmation
- **THEN** FusionCanvas leaves the asset record, links, managed file, and current selection unchanged

#### Scenario: Persistence fails during removal
- **WHEN** the snapshot save fails during a confirmed removal
- **THEN** FusionCanvas keeps the asset record and does not delete the managed file
- **AND** reports a recoverable error
- **AND** preserves the user's context so removal can be retried

#### Scenario: Removal unblocks dependent deletion guards
- **WHEN** the last asset linked to a listing has been removed
- **THEN** the existing listing permanent-deletion guard no longer treats that asset as a blocker

### Requirement: Asset relationships survive workspace reorganization
FusionCanvas SHALL preserve asset records and their context links when listings or groups move within their store, and SHALL keep unlinked assets reachable at store level when an accepted deletion cascade removes their link targets.

#### Scenario: Listing moves to another topic
- **WHEN** a listing with linked assets moves to another active topic in its store
- **THEN** the asset records, links, purposes, and managed files are unchanged
- **AND** the listing's asset surface shows the same assets after the move

#### Scenario: Group deletion cascade unlinks an asset
- **WHEN** an accepted group permanent deletion removes the entity an asset was linked to
- **THEN** the asset record and managed file remain
- **AND** the asset appears in the store-level asset view with an unlinked indicator

### Requirement: Asset operations persist atomically
FusionCanvas SHALL persist asset import, purpose relabeling, and removal as atomic snapshot operations in the active workspace database, reloading the latest snapshot before each mutation and saving once per operation.

#### Scenario: Workspace reloads after asset operations
- **WHEN** a successful import, relabel, or removal is followed by an application or workspace database reload
- **THEN** the assets, links, purposes, and file references match the last successful persisted state

### Requirement: Asset surface follows shared desktop control guidance
FusionCanvas SHALL present the focused asset surface with compact action sizing, tooltips for icon-only commands, keyboard-reachable import, relabel, removal, and cancellation, busy states that prevent duplicate submission, and error states that preserve selection and window context.

#### Scenario: Import is in progress
- **WHEN** an import file copy or save is running
- **THEN** FusionCanvas disables repeated import, relabel, and removal actions until the operation completes
- **AND** reports success or an actionable error without closing the surface

#### Scenario: User completes import from the keyboard
- **WHEN** the user activates the import action without a pointer
- **THEN** the file picker and purpose selection are keyboard accessible
- **AND** the newly imported asset is selected after success

### Requirement: Item-linked exported PNGs act as basic Design files
FusionCanvas SHALL present Item-linked `ExportedImage` assets with `.png` managed-file extensions as Design files without adding a Design entity, ordering, roles, or version history.

#### Scenario: User imports Design files
- **WHEN** Design is current, the Item is editable, and the user imports one or more readable PNG files
- **THEN** each source creates an independent managed copy, Asset record, and Item link
- **AND** every Design file appears in the Design Stage Tool after reload

#### Scenario: User selects a non-PNG file
- **WHEN** the Design import surface receives a file whose extension is not `.png`
- **THEN** FusionCanvas rejects it before copy or persistence
- **AND** reports that basic Design files must be PNG

#### Scenario: Same source is imported twice
- **WHEN** the user imports the same PNG twice
- **THEN** FusionCanvas creates two independent Design files

### Requirement: Design files support preview, export, missing state, and confirmed removal
The Design Stage Tool SHALL allow in-app preview, Export copy, missing-state review, and confirmed permanent removal through managed file and asset boundaries. For generated artwork, removing the image from a Design Area slot SHALL unassign it without deleting its Item-linked Asset or managed PNG; permanent deletion SHALL be unavailable while any slot references that generated asset.

#### Scenario: User previews a Design file
- **WHEN** the managed PNG exists and the user invokes View
- **THEN** FusionCanvas displays an in-app preview of the authoritative managed copy
- **AND** does not require or launch an external application

#### Scenario: User exports a Design file
- **WHEN** the user chooses Export copy and a valid destination
- **THEN** FusionCanvas copies identical bytes from the managed source to that destination
- **AND** does not change the managed source, Asset, Item link, slot assignment, or provenance

#### Scenario: Managed file is missing
- **WHEN** the Design Asset record exists but its managed file is absent
- **THEN** the Design tool shows a missing state
- **AND** disables preview and export with actionable explanation
- **AND** keeps applicable unassignment or confirmed record-removal actions available

#### Scenario: User removes a manual Design file
- **WHEN** the user confirms removal of a non-generated Design file and persistence succeeds
- **THEN** FusionCanvas atomically removes the Asset, Item link, and any applicable slot assignment
- **AND** deletes the managed file on a best-effort basis after the save

#### Scenario: User removes generated artwork from a slot
- **WHEN** the user activates Remove from slot for generated artwork
- **THEN** FusionCanvas clears only that slot assignment
- **AND** keeps the generated Asset, Item link, managed PNG, provenance, warnings, and Supporting Images entry

#### Scenario: User tries to delete assigned generated artwork
- **WHEN** a generated asset remains assigned to one or more Design Area slots
- **THEN** permanent deletion is unavailable
- **AND** guidance directs the user to remove it from every slot first

#### Scenario: User deletes unassigned generated artwork
- **WHEN** the generated asset is unassigned from every slot and the user confirms Delete generated image
- **THEN** FusionCanvas atomically removes the Asset and Item link
- **AND** deletes the managed PNG on a best-effort basis after the save

#### Scenario: Removal persistence fails
- **WHEN** confirmed Design-file removal, generated unassignment, or generated deletion cannot be persisted
- **THEN** the Asset, Item link, slot assignments, provenance, and managed file remain in their previous confirmed state
- **AND** a recoverable error preserves selection and retry context

### Requirement: Design files are not duplicated as generic related assets
FusionCanvas SHALL exclude Design files from the shared Related assets section while keeping other Item-linked assets visible there.

#### Scenario: Item has Design and reference assets
- **WHEN** the Item surface loads
- **THEN** Design PNGs appear only through the Design Stage Tool
- **AND** non-Design related assets remain in the shared Related assets section

### Requirement: Generated artwork remains visible as reviewable history
FusionCanvas SHALL distinguish generated artwork from manually imported Design files through versioned provenance and SHALL show every Item-linked generated asset in Supporting Images, including the asset currently occupying a slot and generated assets later replaced or unassigned. Generated-history ordering SHALL be deterministic with newest generation first.

#### Scenario: User reviews generated history
- **WHEN** one or more generated artwork assets are linked to the Item
- **THEN** Supporting Images lists every generated result newest first
- **AND** identifies its intended Design Area, model, final dimensions, and persistent warnings

#### Scenario: Generated result remains assigned
- **WHEN** a generated asset is both Item-linked and assigned to a slot
- **THEN** it appears in the slot and in Supporting Images as one shared managed asset
- **AND** the UI does not create a duplicate managed file or Asset record

#### Scenario: Generated result is replaced
- **WHEN** a later generated result or manual PNG replaces generated slot artwork
- **THEN** the earlier generated asset remains in Supporting Images with unchanged provenance and managed file
