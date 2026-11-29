## Why

Editing a Mockup Template can feel delayed when the offering has many Variants or Color choices. Name and applicability edits should respond as the user makes them, while the editor keeps derived readiness and coverage accurate without holding up unrelated input.

## What Changes

- Reduce repeated synchronous readiness and validation work caused by template-name and Color applicability edits.
- Keep direct edits visible immediately; update dependent readiness or coverage state from the latest draft and indicate localized work when recalculation takes perceptible time.
- Make large coverage-requirement lists practical to render and navigate without requiring every off-screen row to be realized at once; avoid rebuilding the Color-choice list for a selection-only change.
- Profile and verify the focused editor against a large offering, including the reported 419-Variant scale.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `mockup-template-management`: Keep name and template-level edits responsive while derived state updates.
- `mockup-template-source-images`: Keep Color applicability edits immediate and responsive while readiness feedback updates.
- `mockup-template-coverage-planning`: Present large coverage plans without making the editor wait for every off-screen requirement row to render.

## Impact

- Likely UI and view-model work in `CatalogSetupViewModel` and `MockupTemplateEditorWindow`, with focused changes to readiness calculation and list realization.
- Existing domain readiness and coverage rules remain authoritative; no persistence schema or data migration is expected.
- The primary workflow is editing a template in the focused Store editor. Name entry and per-image Color selection are repeated actions; coverage review is an occasional follow-up action in the same editor.
- Verification will separate direct-input response from derived-state completion, use a large deterministic offering, check that stale calculations cannot replace newer draft results, and retain existing readiness/coverage behavior.
- The change is scoped to this editor. A shared application-wide async framework or general-purpose performance infrastructure is out of scope.
