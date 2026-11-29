# Tasks — Improve Mockup Template Editor Responsiveness

## 1. Reduce synchronous interaction work

- [ ] 1.1 Capture comparable before-and-after timings on a representative 419-Variant offering; report environment, direct input response, and dependent completion separately. Runtime profiling was not part of the existing automated test run.
- [x] 1.2 Separate template-name/save-validation notifications from readiness invalidation so name-only edits reuse the current readiness result.
- [x] 1.3 Reuse one readiness result for dependent presentation; update a toggled Color choice in place while preserving search, ordering, and hidden selections.
- [ ] 1.4 Re-measure the same interactions and identify any remaining runtime bottleneck.

## 2. Keep dependent work local and current

- [x] 2.1 Retain the synchronous readiness path after removing redundant work; no new background readiness worker was introduced without runtime evidence that it is needed.
- [x] 2.2 Keep coverage refresh feedback in its own panel and allow unrelated editor controls to remain interactive. Prevent the save action while source/coverage loading is active.
- [x] 2.3 Guard asynchronous coverage-plan results so a closed or switched editor cannot receive stale results.

## 3. Keep large lists responsive and complete

- [x] 3.1 Virtualize coverage requirement rows with fixed-height, accessible full-text rows; preserve all requirements and their actions. Keep Color choices searchable and update selection ordering incrementally.
- [x] 3.2 Run the existing solution test suite only, as requested. No test files were added or changed.
- [ ] 3.3 Verify late-row scrolling/action reachability in the running editor and repeat the 419-Variant interaction workload; runtime evidence remains outstanding.

## 4. Verify and record

- [x] 4.1 Map the accepted scenarios to evidence and explicitly record what the existing suite does not verify in `verification.md`.
- [x] 4.2 Run strict OpenSpec validation.
- [x] 4.3 Run `dotnet test .\FusionCanvas.sln` using existing tests only.
- [x] 4.4 Review changed-scope UX, UI, architecture, and persistence impact.
