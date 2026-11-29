# In-App Updates Verification

## Planned evidence

| Requirement / scenario group | Planned method | Result | Evidence / limitation |
| --- | --- | --- | --- |
| Stable tagged release publishes aligned setup, checksum, and manifest | Hosted tag workflow plus artifact/release inspection | Pending | Workflow is implemented and strict validation passes; hosted tag evidence remains required before archive. |
| Main candidate builds do not publish stable update metadata | Workflow inspection and hosted candidate run | Pass by inspection | The stable workflow is tag-only; existing `main` package/installer workflows remain artifact-only. |
| Manifest parsing, URL/platform/version policy, and version comparison | Application and Integration unit tests | Pass | `UpdateManifestValidatorTests`, `StableProductVersionTests`, `UpdateServiceTests`, and `UpdateIntegrationTests` pass. |
| Background discovery and `Update available` visibility | Application/view-model tests plus Avalonia headless binding test | Pass | `UpdateViewModelTests` and `SettingsWindowTests.AboutSection_ShowsUpdateCheckAndInstallControls` pass; discovery is started after the main view model is assigned. |
| About manual check and recoverable states | View-model and headless interaction tests | Pass | Focused App tests cover available, ready-to-install, retryable failure, the enabled Cancel action during downloading, return to the available-update state, and About bindings. |
| Download bounds, cancellation, checksum verification, and cleanup | Integration handler/temporary-file tests | Pass | Focused Integration update tests cover manifest bounds/parsing, network failure, cancellation after partial bytes are written, successful verification, declared oversized content, checksum mismatch, and cleanup; HTTP cancellation is delegated through the injected client token. |
| Explicit install handoff and settings flush | Application tests with fake launcher/shutdown coordinator | Pass | `UpdateServiceTests.Apply_FlushesSchedulesInstallerAndRequestsShutdown` verifies flush-before-launch-before-shutdown; completed NSIS smoke evidence remains the installation/data-preservation authority. |
| Development identity and update-install boundary | Release workflow source review, Application/App tests, and About headless coverage | Pass | Source confirms local/candidate defaults and tagged-release opt-in. Update service (12 tests), update view model (12 tests), About headless states (4 tests), and the full solution baseline (2,615 tests) pass. Debug and release-enabled App builds pass with 0 warnings and 0 errors. |
| Utility-rail confirmation and release install flow | Update view-model test plus Avalonia headless rail and confirmation dialog tests | Pass | `DownloadAndInstallAsync_DownloadsVerifiedPackageThenAppliesIt` verifies download-before-apply; `UpdateInstallConfirmationHeadlessTests` verifies explicit cancel and confirm results; `SettingsWindowTests.UtilityRail_UpdateActionIsHiddenUntilAnUpdateIsAvailable` verifies the development-build route opens About without downloading. |
| Release build compiles with installer capability | Release-enabled App project build | Pass | `dotnet build .\src\FusionCanvas.App\FusionCanvas.App.csproj --no-restore -m:1 --nologo -v quiet -p:FusionCanvasReleaseBuild=true` succeeded with 0 errors. NU1900 feed warnings were emitted because nuget.org was unreachable. |
| Real-desktop/Appium coverage | Risk decision and lower-layer evidence | Not planned | The native installer handoff is already covered by the completed installer smoke harness; this module's new logic is deterministic and testable below the desktop boundary. |

## Required completion checks

- `openspec validate add-in-app-updates --strict`
- Focused update tests: passed with the local Nerdbank workaround `-p:GenerateAssemblyVersionInfo=false` because the normal generated `obj` file is locked in this worktree.
- Previous module baseline: passed with 2,164 tests. Current follow-up baseline: `dotnet test .\\FusionCanvas.sln -m:1` passed with 2,615 tests.
- Focused update and rail interaction tests passed: 13 `UpdateViewModelTests`, 2 `UpdateInstallConfirmationHeadlessTests`, and the rail About-routing test.
- Full `dotnet test .\\FusionCanvas.sln --no-restore -m:1 --nologo -v minimal`: passed (2,642 total tests: Domain 306, Application 749, Integration 476, App 1,082, UI Description 29). Restore reported NU1900 because the NuGet vulnerability feed was unreachable; cached dependencies were sufficient to complete the baseline.
- Hosted tagged-release verification and manifest/asset inspection: pending until a deliberate stable tag/release test path is approved.
