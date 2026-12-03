## Context

The Design surface already persists artwork style identity and per-Item contrast. The style selector is content-sized and can clip long selected names. The prompt compiler places contrast after design and print-target instructions and uses product-centered labels. Stores persist extensible context in metadata, and the Store Editor is the established focused surface for occasional Store configuration. Window geometry already has a shared registration and capture/restore lifecycle; the Design Preview uses it, but the Edit artwork color-removal window does not.

The module improves a frequent Design-stage workflow while adding one occasional Store preference and repairing the placement lifecycle of its focused artwork editor. Store configuration stays in Store Editor rather than application Settings or the primary workspace.

## Goals / Non-Goals

**Goals:**

- Make the selected artwork style readable in the Design-stage selector without changing its existing per-Item persistence.
- Make the selected contrast instruction the first compiled prompt instruction and use direct artwork/background language while retaining transparent-background guidance.
- Store a per-Store contrast default and materialize it as the saved per-Item contrast the first time an Item enters Design without one.
- Persist the Edit artwork color-removal window's normal size and position through the shared geometry lifecycle.
- Cover service, persistence, view binding, and geometry registration behavior with deterministic tests.

**Non-Goals:**

- Redesigning the Design tool or the Edit artwork color-removal surface.
- Changing artwork style selection semantics, style management, generated image behavior, or image background transparency.
- Applying future Store default changes to Items whose contrast has already been initialized.
- Addressing the other issues the user identified in the Edit Artwork window; those are a separate follow-up.
- Adding an Appium journey. The changes are compact control, preference, and shared-window-lifecycle updates with deterministic lower-layer and headless coverage.

## Decisions

1. **Keep artwork style selection per Item and fix its visible width.** The Item metadata path already saves the style ID and restores it. Give the selector a useful minimum width in `MainWindow.axaml`; keep the existing selection and add-new interaction in the main Design tool. Do not add an extra editor or alter how styles are saved. A fixed minimum width is preferred to adding new layout behavior or dynamic measurement for this compact selector.

2. **Put the contrast direction first in the compiled default prompt.** Update `ArtworkPromptBuilder` so its first instruction identifies light-colored artwork intended for a dark background or dark-colored artwork intended for a light background. Keep a direct transparent/empty-image-background constraint in that instruction, and retain the independent image transparency option. This makes the intended contrast prominent without asking the image model to paint a background fill. The exact prompt override path remains creator-controlled; contrast changes continue to update the default prompt while preserving a deliberate override.

3. **Persist the default on Store metadata and snapshot it into each Item once.** Add a typed read/write helper for the Store metadata key, preserving unrelated metadata. Store Editor exposes the option with the other Store context fields, saves it through the existing Store save path, and disables editing for archived Stores. Dark on light is the fallback for new or legacy Stores. When `DesignStageService` loads an Item with no valid saved contrast, resolve the current Store default and save that value to Item metadata before returning Design state. Subsequent loads use the Item value, so changing a Store default never changes an existing design. This one-time initialization gives existing Items without the newer preference a stable preference on first Design entry without requiring a bulk database migration. Application-wide settings were rejected because the preference is Store-scoped.

4. **Use the shared geometry lifecycle for Edit artwork.** Give the Global Color Removal window a stable `WindowLayoutKeys` key and register it through `WindowGeometryRegistrar` from `MainWindowWindowCoordinator`, alongside other non-transient windows. Keep transient confirmation dialogs on their defaults. No per-window geometry code is added.

5. **Keep the acceptance checks deterministic.** Test prompt order and both directions in Application tests; Store default normalization and Item initialization/persistence in Application tests, with a persistence round-trip where Store metadata serialization is owned by Integration; verify selector sizing/binding and Store Editor control state with focused Avalonia headless tests; verify geometry registration/restoration behavior with the existing geometry tests or a focused coordinator/view test. A real-desktop check is optional only if native coordinate behavior remains uncertain after those checks.

## Risks / Trade-offs

- [A Store default may be mistaken for a live inherited setting] → Label it as the default for new designs and persist the resolved value on an Item's first Design load.
- [Store metadata may contain unrelated or unknown keys] → Merge only the typed contrast key and retain every unrelated metadata entry.
- [An Item may have an invalid contrast value from old or malformed metadata] → Treat it as unset, initialize from the Store default (or Dark on light), and persist the normalized enum value.
- [Contrast as the first instruction may be obscured by creator-edited prompt text] → Apply first-instruction ordering only to the compiled default; do not prepend content to a deliberate prompt override.
- [Saved window placement may not fit the current display configuration] → Reuse the shared geometry normalizer, including its existing minimum-size and screen-safe clamping behavior.

## Migration Plan

No database schema migration is needed. Store default contrast is an optional Store metadata field; absent and invalid values resolve to Dark on light. Existing Item contrast metadata remains authoritative. Items with no valid saved contrast are initialized from the Store default the first time Design is loaded and then retain that value. Existing local application settings without Edit artwork geometry continue to use the XAML defaults until the window is moved or resized and closed.

## Open Questions

None. The Store-level scope, fallback, first-use Item initialization, and exclusion of other Edit Artwork issues are resolved.

## Implementation Plan

1. **Store preference representation and editing**
   - Inspect the existing Store metadata codec and `StoreManagementService` save/read paths; add a typed artwork-contrast default key and normalization helpers in the existing Store metadata owner rather than adding an application-wide setting or a new database table.
   - Thread the typed value through Store editor state/commands and `StoreEditorWindow.axaml`, placing a clearly labeled `Default artwork contrast for new designs` selector with Store context controls. Keep it bound to the selected Store draft, saved with the existing Save action, unavailable for archived Stores, and covered by existing unsaved-change behavior.
   - Initialize new Store drafts and absent/invalid legacy values to Dark on light. Preserve unknown metadata when the setting is saved.
   - Likely files: `src/FusionCanvas.Application/Stores/StoreManagementService.cs`, its metadata helper/codec, `src/FusionCanvas.App/Stores/StoreEditorWindow.axaml`, the Store Editor view model/coordinator, and mirrored Application, Integration, and App tests.

2. **Per-Item contrast initialization and prompt compilation**
   - In `DesignStageService.LoadDesignStageStateAsync`, read a valid saved Item contrast first. If absent/invalid, resolve the associated Store's default, fall back to Dark on light, and write the resolved enum into Item metadata before returning state only when `ItemWorkflowPolicy` allows Design mutations. For read-only Items, return the resolved display value without saving. Preserve the existing per-Item update path for subsequent user selection.
   - Change `ArtworkPromptBuilder` to put a concise selected contrast direction first and explicitly state that artwork is intended for a dark/light background while the generated image background remains transparent or empty. Do not modify the user prompt override behavior or background-transparency preference.
   - Likely files: `src/FusionCanvas.Application/DesignFiles/DesignStageService.cs`, `src/FusionCanvas.Application/AI/ArtworkPromptBuilder.cs`, related Store/Item metadata codecs, and Application tests for first load, re-open, Store default changes, invalid metadata, and both prompt branches.

3. **Design selector sizing and Store control verification**
   - Add a minimum width to the artwork-style ComboBox in `src/FusionCanvas.App/Views/MainWindow.axaml` that keeps the selected style name legible while respecting the compact command group and available workspace width.
   - Add/extend Avalonia headless tests for the artwork style selector control and Store Editor contrast selector bindings, read-only state, and save-facing selection. Avoid a markup-only existence test.
   - Likely test area: `tests/FusionCanvas.App.Tests/Views` plus existing Design stage view model tests.

4. **Edit artwork geometry registration**
   - Add a stable Edit artwork key in `WindowLayoutKeys` and register `GlobalColorRemovalWindow` through `WindowGeometryRegistrar` in `MainWindowWindowCoordinator` using its declared minimum dimensions and existing application settings geometry store.
   - Ensure registration is released on close through the existing registrar lifecycle. Do not register the transient artwork-adjustment discard confirmation.
   - Likely files: `src/FusionCanvas.App/Views/WindowLayoutKeys.cs`, `src/FusionCanvas.App/Views/MainWindowWindowCoordinator.cs`, and focused App geometry/coordinator tests.

5. **Verification and acceptance evidence**
   - Add focused Application tests for prompt first-line order and contrast branches; Store metadata save/reload and default normalization; Item first-use seeding, re-open stability, and per-Item precedence after Store default changes.
   - Add focused headless UI coverage for selector width/state binding and the Store Editor default control's editable/archived states. Exercise actual geometry lifecycle registration for Edit artwork where the existing test harness permits.
   - Run the relevant focused tests, `dotnet test .\\FusionCanvas.sln`, and strict OpenSpec validation. Record criterion-level evidence in `verification.md`. No live desktop or Appium journey is required; use an optional disposable-data live check only if native window geometry requires evidence unavailable in headless tests.

## Acceptance-to-Verification Mapping

| Acceptance scenario | Planned verification |
|---|---|
| Editable design inherits and saves the Store default | `DesignStageServiceTests`: Item metadata is initialized from Store metadata and persists on reload. |
| Existing design keeps saved contrast when Store default changes | `DesignStageServiceTests`: saved Item enum wins over a changed Store default after reload. |
| Missing/invalid Store default falls back to Dark on light | Store metadata/service tests and `DesignStageServiceTests` for legacy/invalid values. |
| Read-only design does not persist inherited contrast | `DesignStageServiceTests`: state shows the Store default while repository Item metadata remains unchanged. |
| Light on dark is the first instruction and preserves empty background | `ArtworkPromptCompilerTests` asserts opening instruction, intended background wording, and no fill request. |
| Dark on light is the first instruction and preserves empty background | `ArtworkPromptCompilerTests` asserts opening instruction, intended background wording, and no fill request. |
| Contrast changes update the default while saved prompt overrides remain intact | Existing prompt preference service/view-model tests extended for prompt ordering and contrast persistence. |
| Contrast remains separate from transparency | Existing Design stage preference tests assert transparency is unchanged when contrast changes. |
| Store default saves, reloads, and is unavailable for archived Stores | Store management service tests plus Store Editor headless binding/state test. |
| Artwork style name remains visible in selector | Design-stage Avalonia headless test checks selector minimum width and selected item binding. |
| Edit artwork window reopens at its last placement | Shared window geometry lifecycle/coordinator test verifies stable key registration and restored bounds. |
| Transient confirmation remains unregistered | Geometry registration test or existing confirmation-window coverage verifies no key is registered for the discard prompt. |
