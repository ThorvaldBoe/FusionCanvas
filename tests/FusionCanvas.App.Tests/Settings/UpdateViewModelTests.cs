using FusionCanvas.App.Commands;
using FusionCanvas.App.Settings;
using FusionCanvas.Application.Telemetry;
using FusionCanvas.Application.Updates;
using System.Windows.Input;

namespace FusionCanvas.App.Tests.Settings;

public sealed class UpdateViewModelTests
{
    [Fact]
    public async Task CheckAndDownload_ExposeActionableStates()
    {
        var service = new FakeUpdateService
        {
            CheckResult = new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, Manifest("0.3.0")),
            Package = new VerifiedUpdatePackage(Manifest("0.3.0"), "C:\\Temp\\setup.exe")
        };
        var vm = new UpdateViewModel(service);

        vm.CheckCommand.Execute(null);
        await ((AsyncRelayCommand)vm.CheckCommand).ExecutionTask!.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(UpdatePresentationStatus.UpdateAvailable, vm.Status);
        Assert.True(vm.IsUpdateActionVisible);

        vm.UpdateCommand.Execute(null);
        await ((AsyncRelayCommand)vm.UpdateCommand).ExecutionTask!.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(UpdatePresentationStatus.ReadyToInstall, vm.Status);
        Assert.True(vm.IsReadyToInstall);
    }

    [Fact]
    public async Task DevelopmentBuild_CanCheckButCannotDownloadOrInstall()
    {
        var service = new FakeUpdateService
        {
            CheckResult = new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, Manifest("0.3.0")),
            Package = new VerifiedUpdatePackage(Manifest("0.3.0"), "C:\\Temp\\setup.exe")
        };
        var vm = new UpdateViewModel(service, allowInstallUpdates: false);

        await ExecuteAsync(vm.CheckCommand);

        Assert.True(vm.IsUpdateAvailable);
        Assert.True(vm.IsUpdateActionVisible);
        Assert.Contains("available for installed builds", vm.StatusMessage, StringComparison.Ordinal);
        Assert.False(vm.IsDownloadCommandVisible);
        Assert.False(vm.UpdateCommand.CanExecute(null));
        Assert.False(vm.InstallCommand.CanExecute(null));
        Assert.Empty(service.Downloads);
    }

    [Fact]
    public async Task DownloadAndInstallAsync_DownloadsVerifiedPackageThenAppliesIt()
    {
        var service = new FakeUpdateService
        {
            CheckResult = new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, Manifest("0.3.0")),
            Package = new VerifiedUpdatePackage(Manifest("0.3.0"), "C:\\Temp\\setup.exe")
        };
        var vm = new UpdateViewModel(service);
        await ExecuteAsync(vm.CheckCommand);

        await vm.DownloadAndInstallAsync();

        Assert.Single(service.Downloads);
        Assert.Equal(1, service.ApplyCount);
        Assert.Equal(UpdatePresentationStatus.Installing, vm.Status);
    }

    [Fact]
    public async Task ChangingTrackClearsTheOldCandidateAndRechecksThatTrack()
    {
        var service = new FakeUpdateService { CheckResult = new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, Manifest("0.3.0")) };
        var savedTrack = UpdateTrack.Stable;
        var vm = new UpdateViewModel(service, trackChanged: track => savedTrack = track);
        await ExecuteAsync(vm.CheckCommand);
        Assert.True(vm.IsUpdateAvailable);

        vm.SelectedTrack = UpdateTrack.Preview;

        Assert.Equal(UpdateTrack.Preview, savedTrack);
        Assert.Equal(UpdateTrack.Preview, service.LastTrack);
        Assert.Equal(UpdatePresentationStatus.UpdateAvailable, vm.Status);
        Assert.Equal(2, service.CheckTracks.Count);
    }

    [Fact]
    public async Task CheckFailure_IsVisibleAndRetryable()
    {
        const string rawMessage = "https://updates.example.test/?token=secret";
        var service = new FakeUpdateService { CheckException = new HttpRequestException(rawMessage) };
        var vm = new UpdateViewModel(service);

        vm.CheckCommand.Execute(null);
        await ((AsyncRelayCommand)vm.CheckCommand).ExecutionTask!.WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal(UpdatePresentationStatus.Error, vm.Status);
        Assert.True(vm.HasError);
        Assert.True(vm.CheckCommand.CanExecute(null));
        Assert.Equal("We couldn't check for updates. Check your internet connection and try again.", vm.ErrorMessage);
        Assert.DoesNotContain(rawMessage, vm.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CheckFailure_RecordsSafeUpdaterTelemetryWithoutChangingError()
    {
        const string secret = "https://updates.example.test/?token=private";
        var recorder = new RecordingTelemetryRecorder();
        var vm = new UpdateViewModel(
            new FakeUpdateService { CheckException = new HttpRequestException(secret, null, System.Net.HttpStatusCode.ServiceUnavailable) },
            currentVersion: "0.2.0-preview.14",
            telemetryRecorder: recorder);

        await ExecuteAsync(vm.CheckCommand);

        var record = Assert.Single(recorder.Events);
        Assert.Equal("Updates", record.Area);
        Assert.Equal("UpdateCheckFailed", record.Name);
        Assert.Contains("HttpRequestException", record.Message, StringComparison.Ordinal);
        Assert.Contains("currentVersion", record.MetadataJson, StringComparison.Ordinal);
        Assert.Contains("httpStatus", record.MetadataJson, StringComparison.Ordinal);
        Assert.Contains("503", record.MetadataJson, StringComparison.Ordinal);
        Assert.DoesNotContain(secret, record.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(secret, record.MetadataJson, StringComparison.Ordinal);
        Assert.Equal("We couldn't check for updates. Check your internet connection and try again.", vm.ErrorMessage);
    }

    [Fact]
    public async Task CheckFailure_TelemetryRecorderFailureDoesNotChangeUpdateResult()
    {
        var vm = new UpdateViewModel(
            new FakeUpdateService { CheckException = new IOException("offline") },
            telemetryRecorder: new RecordingTelemetryRecorder { ThrowOnRecord = true });

        await ExecuteAsync(vm.CheckCommand);

        Assert.Equal(UpdatePresentationStatus.Error, vm.Status);
        Assert.Equal("We couldn't check for updates. Try again later.", vm.ErrorMessage);
    }

    [Fact]
    public async Task CheckFailure_DebugModeDisabledDoesNotRecordTelemetry()
    {
        var recorder = new RecordingTelemetryRecorder { IsCaptureEnabledValue = false };
        var vm = new UpdateViewModel(
            new FakeUpdateService { CheckException = new IOException("offline") },
            telemetryRecorder: recorder);

        await ExecuteAsync(vm.CheckCommand);

        Assert.Empty(recorder.Events);
        Assert.Equal(UpdatePresentationStatus.Error, vm.Status);
    }

    [Fact]
    public async Task MalformedManifest_UsesSafeGuidance()
    {
        const string rawMessage = "secret response payload";
        var vm = new UpdateViewModel(new FakeUpdateService
        {
            CheckException = new System.Text.Json.JsonException(rawMessage)
        });

        vm.CheckCommand.Execute(null);
        await ((AsyncRelayCommand)vm.CheckCommand).ExecutionTask!.WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal("The update information couldn't be read. Try again later.", vm.ErrorMessage);
        Assert.DoesNotContain(rawMessage, vm.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DownloadFailure_UsesSafeFilesystemGuidanceAndOffersRetry()
    {
        const string rawMessage = "C:\\Users\\owner\\AppData\\Local\\FusionCanvas\\updates\\setup.exe";
        var service = new FakeUpdateService
        {
            CheckResult = new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, Manifest("0.3.0")),
            DownloadException = new IOException(rawMessage)
        };
        var vm = new UpdateViewModel(service);

        await ExecuteAsync(vm.CheckCommand);
        await ExecuteAsync(vm.UpdateCommand);

        Assert.Equal(UpdatePresentationStatus.Error, vm.Status);
        Assert.True(vm.IsDownloadRetryAvailable);
        Assert.True(vm.IsDownloadCommandVisible);
        Assert.True(vm.UpdateCommand.CanExecute(null));
        Assert.Equal("We couldn't save the update. Check available disk space and permissions, then try again.", vm.ErrorMessage);
        Assert.DoesNotContain(rawMessage, vm.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ChecksumFailure_UsesSafeVerificationGuidance()
    {
        const string rawMessage = "checksum failed for https://updates.example.test/setup.exe?token=secret";
        var service = new FakeUpdateService
        {
            CheckResult = new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, Manifest("0.3.0")),
            DownloadException = new InvalidOperationException(rawMessage)
        };
        var vm = new UpdateViewModel(service);

        await ExecuteAsync(vm.CheckCommand);
        await ExecuteAsync(vm.UpdateCommand);

        Assert.Equal("The downloaded update could not be verified. Try downloading it again later.", vm.ErrorMessage);
        Assert.DoesNotContain(rawMessage, vm.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DownloadCancellation_ReturnsToAvailableWithoutError()
    {
        var service = new FakeUpdateService
        {
            CheckResult = new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, Manifest("0.3.0")),
            BlockDownload = true
        };
        var vm = new UpdateViewModel(service);

        await ExecuteAsync(vm.CheckCommand);
        vm.UpdateCommand.Execute(null);
        await service.DownloadStarted.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(UpdatePresentationStatus.Downloading, vm.Status);
        Assert.True(vm.IsCancelVisible);
        Assert.True(vm.CancelCommand.CanExecute(null));

        vm.CancelCommand.Execute(null);
        await ((AsyncRelayCommand)vm.UpdateCommand).ExecutionTask!.WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal(UpdatePresentationStatus.UpdateAvailable, vm.Status);
        Assert.Null(vm.ErrorMessage);
        Assert.False(vm.IsDownloadRetryAvailable);
        Assert.False(vm.IsCancelVisible);
        Assert.True(vm.UpdateCommand.CanExecute(null));
    }

    [Fact]
    public async Task InstallFailure_UsesSafeInstallerGuidanceAndKeepsInstallAvailable()
    {
        const string rawMessage = "The installer process could not be started for C:\\Users\\owner\\secret.exe";
        var service = new FakeUpdateService
        {
            CheckResult = new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, Manifest("0.3.0")),
            Package = new VerifiedUpdatePackage(Manifest("0.3.0"), "C:\\Temp\\setup.exe"),
            ApplyException = new System.ComponentModel.Win32Exception(5, rawMessage)
        };
        var vm = new UpdateViewModel(service);

        await ExecuteAsync(vm.CheckCommand);
        await ExecuteAsync(vm.UpdateCommand);
        await ExecuteAsync(vm.InstallCommand);

        Assert.Equal(UpdatePresentationStatus.ReadyToInstall, vm.Status);
        Assert.True(vm.HasError);
        Assert.True(vm.InstallCommand.CanExecute(null));
        Assert.Equal("We couldn't start the installer. Check that FusionCanvas can access its installation folder, then try again.", vm.ErrorMessage);
        Assert.DoesNotContain(rawMessage, vm.ErrorMessage, StringComparison.Ordinal);
    }

    private static async Task ExecuteAsync(ICommand command)
    {
        command.Execute(null);
        await ((AsyncRelayCommand)command).ExecutionTask!.WaitAsync(TimeSpan.FromSeconds(3));
    }

    private static UpdateManifest Manifest(string version) => new(
        UpdateManifestValidator.CurrentSchemaVersion,
        version,
        UpdatePlatform.WindowsX64,
        version.Contains("-preview.", StringComparison.Ordinal) ? UpdateTrack.Preview : UpdateTrack.Stable,
        "v" + version,
        new string('C', 40),
        new Uri($"https://github.com/ThorvaldBoe/FusionCanvas/releases/download/v{version}/FusionCanvas-{version}-win-x64-Setup.exe"),
        new string('A', 64),
        new Uri($"https://github.com/ThorvaldBoe/FusionCanvas/releases/tag/v{version}"),
        new Uri($"https://github.com/ThorvaldBoe/FusionCanvas/releases/download/v{version}/FusionCanvas-{version}-win-x64-Setup.exe.sigstore.json"));

    private sealed class FakeUpdateService : IUpdateService
    {
        public UpdateCheckResult CheckResult { get; set; } = new(UpdateCheckStatus.UpToDate, null);
        public VerifiedUpdatePackage? Package { get; set; }
        public Exception? CheckException { get; set; }
        public Exception? DownloadException { get; set; }
        public Exception? ApplyException { get; set; }
        public bool BlockDownload { get; set; }
        public TaskCompletionSource<bool> DownloadStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public List<UpdateTrack> CheckTracks { get; } = [];
        public List<UpdateManifest> Downloads { get; } = [];
        public int ApplyCount { get; private set; }
        public UpdateTrack LastTrack => CheckTracks.LastOrDefault();

        public Task<UpdateCheckResult> CheckForUpdateAsync(UpdateTrack track = UpdateTrack.Stable, CancellationToken cancellationToken = default)
        {
            CheckTracks.Add(track);
            return CheckException is null ? Task.FromResult(CheckResult) : Task.FromException<UpdateCheckResult>(CheckException);
        }

        public async Task<VerifiedUpdatePackage> DownloadAsync(UpdateManifest manifest, IProgress<UpdateDownloadProgress>? progress = null, CancellationToken cancellationToken = default)
        {
            Downloads.Add(manifest);
            if (BlockDownload)
            {
                DownloadStarted.TrySetResult(true);
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            if (DownloadException is not null)
            {
                throw DownloadException;
            }
            return Package ?? throw new InvalidOperationException();
        }

        public Task ApplyAsync(VerifiedUpdatePackage package, CancellationToken cancellationToken = default)
        {
            ApplyCount++;
            return ApplyException is null ? Task.CompletedTask : Task.FromException(ApplyException);
        }
    }

    private sealed class RecordingTelemetryRecorder : ITelemetryRecorder
    {
        public bool IsCaptureEnabledValue { get; init; } = true;
        public bool IsCaptureEnabled => IsCaptureEnabledValue;
        public bool ThrowOnRecord { get; init; }
        public List<TelemetryEventRequest> Events { get; } = [];

        public Task RecordAsync(TelemetryEventRequest request, CancellationToken cancellationToken = default)
        {
            if (ThrowOnRecord) throw new IOException("telemetry unavailable");
            Events.Add(request);
            return Task.CompletedTask;
        }
    }
}
