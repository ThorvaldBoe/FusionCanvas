## Context

The Design stage already has a collapsed `Image prompt and contrast` expander, an editable prompt, persistent per-Item contrast and prompt override preferences, and a deterministic compiler. The compiler currently appends current SLL composition note, triangle relationship, and ASCII sketch whenever the SLL is valid. Contrast currently directs foreground color and background treatment, but does not distinguish text from illustration. See the proposal and `design-artwork-prompting` delta spec for the desired behavior.

## Goals / Non-Goals

**Goals:**

- Let creators opt into concise SLL layout guidance; default the per-Item option off and never send raw ASCII art.
- Make text color and outline rules explicit for both contrast choices while allowing naturally colored illustration details to remain readable using contrast-matched outlines.
- Preserve prompt edits and keep prompt inclusion, contrast, and image background transparency as separate state.

**Non-Goals:**

- Redesigning the Design stage or adding a separate prompt editor.
- Automatically interpreting the SLL ASCII sketch with an image or language model.
- Forcing the entire illustration to one color or requiring an outline around all illustration elements.
- Changing output canvas dimensions, provider capabilities, or transparency behavior.

## Decisions

1. **Use the existing prompt pane and persist a per-Item boolean.** Add an `Include SLL composition guidance` checkbox in the current expander next to contrast. Use absent metadata as false, so existing Items need no migration. The control is available only when the Design tool is editable, consistent with the existing contrast and prompt controls. It remains a preference even when the Item has no usable SLL; in that state it contributes no SLL text.

   *Alternative considered:* a temporary generation-only option. Rejected because it would be surprising for the pane's setting to disappear when the Item is reopened and would not align with the existing persisted contrast preference.

2. **Compile only the two authored prose fields from a valid, current SLL.** When enabled, include a compact natural-language layout summary derived from `Notes.Composition` and `Triangle.Relationship`. Never include `AsciiSketch`, SLL assumptions, or product/style assumptions. Keep the existing fingerprint and phrase validation gates. If the SLL is absent, stale, malformed, or invalid, omit its guidance regardless of the checkbox; retain the user's enabled preference so it can apply if the SLL is corrected.

   *Alternative considered:* include the raw ASCII sketch when enabled. Rejected because the creator approved a concise layout summary and raw characters can be interpreted as visual content or compete with the exact phrase.

3. **Make contrast instructions layer-specific and conditional.** For Light on dark, direct text to light colors with no outline. Permit naturally necessary dark illustration details, with a light outline only where they would blend into the dark product. Reverse light/dark instructions for Dark on light. Do not mandate outlines for all graphic elements. Leave background transparency instructions separate.

   *Alternative considered:* restrict the whole image to a single light/dark palette. Rejected because some subjects need recognizable natural colors and can look like a negative image under a global restriction.

4. **Preserve creator-authored prompt text on preference changes.** Thread the SLL preference into default prompt compilation and saved stage state. Changing contrast or SLL inclusion persists preferences and recompiles the default, but existing logic retains a custom prompt override. `Reset to default` clears that override and rebuilds from current Concept, Niche, SLL preference, contrast, and Design Area values. Generation continues to send the exact text currently shown in the prompt editor.

## Risks / Trade-offs

- [Prose SLL fields may still be long or redundant] → Keep the ASCII sketch excluded and use concise prompt section wording; validate compiled prompts for omitted and enabled states.
- [Creators may expect an enabled option to affect a stale SLL] → Keep the checkbox enabled and persisted, but omit the stale guidance and rely on the existing current-Concept prompt content until the SLL is regenerated.
- [A provider may not obey text/no-outline constraints] → Make the text rules explicit and higher priority in the contrast section; deterministic tests verify prompt construction, not provider image quality.

## Migration Plan

No database migration is required. Store the preference in Item metadata with a new key; absence reads as false. Existing prompt overrides and contrast values remain unchanged. Rollback can ignore the new metadata key without affecting older clients or artwork.

## Open Questions

None.

## Implementation Plan

1. **Application prompt compilation and persistence**
   - Add a metadata key for the SLL-inclusion preference in `ItemMetadataCodec` and parse it as false when absent or unrecognized.
   - Thread the preference through `DesignStageService.BuildState`, `ArtworkPromptCompiler.BuildDefault`, `ArtworkPromptContext`, and `ArtworkPromptBuilder`.
   - Make `ReadCompositionGuidance` conditional on the preference and concatenate only `Notes.Composition` and `Triangle.Relationship`; preserve existing stale fingerprint, JSON validity, and phrase validation checks. Do not pass `AsciiSketch` to the prompt builder.
   - Extend `SaveArtworkPromptPreferencesAsync` and its view-model caller to persist this setting together with contrast and prompt override. Rebuild default state on preference changes while retaining an existing custom prompt override.

2. **Prompt contrast directions**
   - Update both branches in `ArtworkPromptBuilder` to specify text color/no-outline rules and the conditional contrasting outline for illustration details, with light/dark rules reversed as specified. Keep background transparency independent.
   - Preserve the exact prompt override path and provider request text.

3. **Design UI**
   - Add a bound checkbox named `Include SLL composition guidance` within the existing collapsed `Image prompt and contrast` expander in `MainWindow.axaml`, with short helper text that it adds a concise layout summary from a current SLL and excludes the sketch.
   - Follow contrast control read-only behavior and expose an AutomationProperties name/ID. No new navigation, window, or unsaved-draft flow is introduced.

4. **Tests and verification**
   - Extend `ArtworkPromptCompilerTests` and/or builder tests for both contrast directions, no text outlines, conditional illustration outline guidance, SLL off/on, raw sketch exclusion, and stale/malformed/phrase-invalid SLL omission.
   - Extend `DesignStageToolViewModelTests` and Application service tests for default-off state, persistence/reload, preference updates, custom prompt preservation, reset behavior, and independence from background transparency.
   - Add focused Avalonia headless assertions for checkbox presence, label/accessibility binding, read-only disabling, and two-way state binding. These framework risks warrant one headless view check; a real-desktop Appium journey is not warranted for this compact control change.
   - Run focused tests during implementation, then `dotnet test .\FusionCanvas.sln`, strict OpenSpec validation, and the scoped completion QA required by the repository.

## Acceptance-to-Verification Mapping

| Acceptance scenario | Planned evidence |
|---|---|
| Current default reflects Concept/Store and SLL is omitted by default | Application compiler test with absent and false preference |
| Enabled current SLL adds concise prose and no ASCII sketch | Compiler test asserting prose fields and absence of sketch characters/text |
| Stale, malformed, or phrase-invalid SLL is omitted while preference stays enabled | Compiler tests plus persistence/reload service test |
| Edited prompt is sent and restored | Existing request path tests plus custom-prompt persistence regression test |
| Reset uses current SLL preference and sources | View-model/service reset test |
| Stale SLL never contributes composition guidance | Existing stale-SLL test extended for enabled preference |
| Light on dark uses light unoutlined text and conditional light illustration outlines | Prompt builder exact guidance assertion |
| Dark on light uses dark unoutlined text and conditional dark illustration outlines | Prompt builder exact guidance assertion |
| Contrast does not change transparency | View-model/service preference test |
| Control is discoverable, bound, and disabled when read-only | Avalonia headless view test |
