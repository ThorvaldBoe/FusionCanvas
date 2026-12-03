using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using FusionCanvas.App.StageTools;
using FusionCanvas.Application.DesignFiles;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace FusionCanvas.App.Tests;

public sealed class GlobalColorRemovalTests
{
    [AvaloniaFact]
    public void ViewModel_DisplayBackgroundColorsDoNotDirtyArtworkEdits()
    {
        var options = new[]
        {
            new DesignPreviewColorOption(Guid.NewGuid(), "Navy", "#123456", 0),
            new DesignPreviewColorOption(Guid.NewGuid(), "Unmapped", null, 1)
        };
        using var viewModel = new GlobalColorRemovalViewModel(
            new StubGlobalColorRemovalService(), Guid.NewGuid(), Guid.NewGuid(), "design.png", catalogPreviewColors: options);

        var navy = Assert.Single(viewModel.CatalogPreviewColors, value => value.Name == "Navy");
        var unmapped = Assert.Single(viewModel.CatalogPreviewColors, value => value.Name == "Unmapped");
        Assert.True(navy.IsAvailable);
        Assert.False(unmapped.IsAvailable);
        Assert.Contains("RGB unavailable", unmapped.ToolTip);

        viewModel.SelectCatalogPreviewColor(navy.Hex);
        Assert.Equal("#123456", viewModel.PreviewBackgroundHex);
        Assert.True(navy.IsSelected);
        Assert.False(viewModel.IsDirty);
        Assert.False(viewModel.CanApply);

        viewModel.BackgroundRed = 200;
        viewModel.BackgroundGreen = 100;
        viewModel.BackgroundBlue = 50;
        Assert.Equal("#C86432", viewModel.PreviewBackgroundHex);
        Assert.False(viewModel.IsDirty);
        Assert.False(viewModel.CanApply);
    }

    [AvaloniaFact]
    public void ViewModel_BackgroundToggleShowsTransparencyAndPreservesSelectedColor()
    {
        using var viewModel = new GlobalColorRemovalViewModel(
            new StubGlobalColorRemovalService(), Guid.NewGuid(), Guid.NewGuid(), "design.png");

        Assert.True(viewModel.IsPreviewBackgroundEnabled);
        Assert.Equal("#FFFFFF", viewModel.PreviewBackgroundHex);
        Assert.Equal(5, viewModel.QuickPreviewColors.Count);
        Assert.Equal(new[] { "#000000", "#FFFFFF", "#1E3A8A", "#166534", "#991B1B" },
            viewModel.QuickPreviewColors.Select(option => option.Hex));
        viewModel.SelectQuickPreviewColor("#1E3A8A");
        Assert.Equal("#1E3A8A", viewModel.PreviewBackgroundHex);
        Assert.False(viewModel.IsDirty);
        Assert.False(viewModel.CanApply);
        viewModel.SelectQuickPreviewColor("#FFFFFF");
        Assert.Equal("#FFFFFF", viewModel.PreviewBackgroundHex);
        viewModel.BackgroundRed = 30;
        viewModel.BackgroundGreen = 60;
        viewModel.BackgroundBlue = 90;
        Assert.Equal("#1E3C5A", viewModel.PreviewBackgroundHex);

        viewModel.IsPreviewBackgroundEnabled = false;
        Assert.Null(viewModel.PreviewBackgroundColor);
        Assert.Equal("Transparent canvas", viewModel.PreviewBackgroundHex);
        Assert.False(viewModel.IsDirty);
        Assert.False(viewModel.CanApply);

        viewModel.IsPreviewBackgroundEnabled = true;
        Assert.Equal("#1E3C5A", viewModel.PreviewBackgroundHex);
        Assert.Equal(Avalonia.Media.Color.FromRgb(30, 60, 90), viewModel.PreviewBackgroundColor);
        Assert.False(viewModel.IsDirty);
        Assert.False(viewModel.CanApply);
    }

    [AvaloniaFact]
    public async Task ViewModel_UsesHexColorAndPreventsApplyUntilPreviewIsValid()
    {
        var service = new StubGlobalColorRemovalService();
        using var viewModel = new GlobalColorRemovalViewModel(service, Guid.NewGuid(), Guid.NewGuid(), "design.png");

        await viewModel.LoadAsync(TestContext.Current.CancellationToken);

        Assert.False(viewModel.HasPickedColor);
        Assert.False(viewModel.CanApply);
        Assert.Contains("Drag the blue bounds", viewModel.StatusMessage);
        Assert.NotNull(viewModel.SourceBounds);

        viewModel.PickedColorHex = "#000000";
        await viewModel.UseHexColorAsync(TestContext.Current.CancellationToken);

        Assert.True(viewModel.HasPickedColor);
        Assert.True(viewModel.HasPreview);
        Assert.False(viewModel.CanApply);
        Assert.True(viewModel.CanRemoveColor);
        Assert.Contains("everywhere", viewModel.WarningMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, service.PreviewCalls);

        viewModel.TolerancePercent = 15;
        await Task.Delay(180, TestContext.Current.CancellationToken);
        Assert.Equal(0.15, service.LastTolerance, precision: 3);

        await viewModel.StageRemovalAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, viewModel.StagedRemovalCount);
        Assert.True(viewModel.CanApply);
    }

    [AvaloniaFact]
    public async Task ViewModel_TypingHexColorRequiresStageBeforeApply()
    {
        var service = new StubGlobalColorRemovalService();
        using var viewModel = new GlobalColorRemovalViewModel(service, Guid.NewGuid(), Guid.NewGuid(), "design.png");
        await viewModel.LoadAsync(TestContext.Current.CancellationToken);

        viewModel.PickedColorHex = "#000000";
        await TestSupport.HeadlessUiWait.UntilAsync(() => viewModel.HasPreview, "typed hex color preview is ready");

        Assert.False(viewModel.CanApply);
        Assert.True(viewModel.CanRemoveColor);
        await viewModel.StageRemovalAsync(TestContext.Current.CancellationToken);
        Assert.True(viewModel.CanApply);
        Assert.Equal(1, service.PreviewCalls);
        var result = await viewModel.ApplyAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.NotNull(service.LastParameters);
        Assert.Equal(new GlobalColorRemovalColor(0, 0, 0), Assert.Single(service.LastParameters!).Color);
    }

    [AvaloniaFact]
    public async Task ViewModel_StagesMultipleColorsAndAppliesThemTogether()
    {
        var service = new StubGlobalColorRemovalService();
        using var viewModel = new GlobalColorRemovalViewModel(service, Guid.NewGuid(), Guid.NewGuid(), "design.png");
        await viewModel.LoadAsync(TestContext.Current.CancellationToken);

        viewModel.PickedColorHex = "#000000";
        await viewModel.UseHexColorAsync(TestContext.Current.CancellationToken);
        await viewModel.StageRemovalAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, viewModel.StagedRemovalCount);
        Assert.False(viewModel.HasPickedColor);

        viewModel.PickedColorHex = "#FFFFFF";
        await viewModel.UseHexColorAsync(TestContext.Current.CancellationToken);
        await viewModel.StageRemovalAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, viewModel.StagedRemovalCount);

        var result = await viewModel.ApplyAsync(TestContext.Current.CancellationToken);
        Assert.True(result.Succeeded);
        Assert.Equal(2, service.LastParameters.Count);
        Assert.Equal(["#000000", "#FFFFFF"], service.LastParameters.Select(parameter => parameter.Color.ToHex()));
    }

    [AvaloniaFact]
    public async Task ViewModel_NoMatchOrAllArtworkPreviewsCannotBeStaged()
    {
        foreach (var preview in new[] { (Matched: 0, Visible: 2), (Matched: 2, Visible: 2) })
        {
            var service = new StubGlobalColorRemovalService
            {
                PreviewMatchedPixelCount = preview.Matched,
                PreviewVisiblePixelCount = preview.Visible
            };
            using var viewModel = new GlobalColorRemovalViewModel(service, Guid.NewGuid(), Guid.NewGuid(), "design.png");
            await viewModel.LoadAsync(TestContext.Current.CancellationToken);
            viewModel.PickedColorHex = "#000000";
            await viewModel.UseHexColorAsync(TestContext.Current.CancellationToken);

            Assert.False(viewModel.CanRemoveColor);
            Assert.False(viewModel.CanApply);
            Assert.False(viewModel.IsDirty);
            await viewModel.StageRemovalAsync(TestContext.Current.CancellationToken);
            Assert.Equal(0, viewModel.StagedRemovalCount);
        }
    }

    [AvaloniaFact]
    public async Task Window_CancelDiscardsStagedColorDraftWithoutApplying()
    {
        var service = new StubGlobalColorRemovalService();
        using var viewModel = new GlobalColorRemovalViewModel(service, Guid.NewGuid(), Guid.NewGuid(), "design.png");
        await viewModel.LoadAsync(TestContext.Current.CancellationToken);
        viewModel.PickedColorHex = "#000000";
        await viewModel.UseHexColorAsync(TestContext.Current.CancellationToken);
        await viewModel.StageRemovalAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, viewModel.StagedRemovalCount);
        Assert.Equal(1, service.RenderDraftCalls);
        Assert.Equal(0, service.ApplyCalls);

        var window = new GlobalColorRemovalWindow { DataContext = viewModel };
        try
        {
            window.Show();
            window.UpdateLayout();
            var cancel = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button => Equals(button.Content, "Cancel"));
            cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await TestSupport.HeadlessUiWait.UntilAsync(() => !window.IsVisible, "cancel closes the unsaved color draft");

            Assert.Equal(1, service.RenderDraftCalls);
            Assert.Equal(0, service.ApplyCalls);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ViewModel_AppliesPlacementOnlyWithoutRequiringColorSelection()
    {
        var service = new StubGlobalColorRemovalService();
        using var viewModel = new GlobalColorRemovalViewModel(service, Guid.NewGuid(), Guid.NewGuid(), "design.png");
        await viewModel.LoadAsync(TestContext.Current.CancellationToken);

        var target = new ArtworkPixelRectangle(0.25, 0.25, 0.5, 0.5);
        viewModel.UpdateArtworkAdjustmentBounds(target);

        Assert.True(viewModel.CanApply);
        var result = await viewModel.ApplyAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Empty(service.LastParameters);
        Assert.Equal(target, service.LastTargetBounds);
    }

    [AvaloniaFact]
    public async Task Window_RendersAccessibleControlsAndApplyClosesTheWindow()
    {
        var service = new StubGlobalColorRemovalService();
        using var viewModel = new GlobalColorRemovalViewModel(service, Guid.NewGuid(), Guid.NewGuid(), "design.png");
        await viewModel.LoadAsync(TestContext.Current.CancellationToken);
        viewModel.PickedColorHex = "#000000";
        await viewModel.UseHexColorAsync(TestContext.Current.CancellationToken);

        var window = new GlobalColorRemovalWindow { DataContext = viewModel };
        try
        {
            window.Show();
            window.UpdateLayout();

            Assert.Equal(900, window.Width);
            Assert.Equal(720, window.Height);
            Assert.Equal(560, window.MinWidth);
            Assert.Equal(480, window.MinHeight);
            var layout = Assert.IsType<Grid>(window.Content);
            Assert.Equal(new Thickness(24), layout.Margin);
            Assert.Equal(14, layout.RowSpacing);
            Assert.NotNull(window.GetVisualDescendants().OfType<ArtworkAdjustmentSurface>().SingleOrDefault(surface => surface.Source is Bitmap));
            Assert.Single(window.GetVisualDescendants().OfType<Slider>());
            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), button => Equals(button.Content, "Apply"));
            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), button => Equals(button.Content, "Cancel"));

            var slider = Assert.Single(window.GetVisualDescendants().OfType<Slider>());
            slider.Value = 20;
            Assert.Equal(20, viewModel.TolerancePercent);
            await TestSupport.HeadlessUiWait.UntilAsync(() => viewModel.HasPreview && !viewModel.IsBusy, "tolerance preview is ready before removal");

            var removeColor = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button => Equals(button.Content, "Remove color"));
            Assert.True(viewModel.CanRemoveColor);
            removeColor.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await TestSupport.HeadlessUiWait.UntilAsync(() => viewModel.StagedRemovalCount == 1 && !viewModel.IsBusy, "removal stages before apply");

            var apply = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button => Equals(button.Content, "Apply"));
            apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await TestSupport.HeadlessUiWait.UntilAsync(() => !window.IsVisible, "color removal window closes after apply");

            Assert.Equal(1, service.ApplyCalls);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Window_TypingHexIntoColorFieldRequiresRemoveColorBeforeApply()
    {
        var service = new StubGlobalColorRemovalService();
        using var viewModel = new GlobalColorRemovalViewModel(service, Guid.NewGuid(), Guid.NewGuid(), "design.png");
        await viewModel.LoadAsync(TestContext.Current.CancellationToken);
        var window = new GlobalColorRemovalWindow { DataContext = viewModel };
        try
        {
            window.Show();
            window.UpdateLayout();
            var hexInput = Assert.Single(window.GetVisualDescendants().OfType<TextBox>(),
                textBox => AutomationProperties.GetName(textBox) == "Selected color hex value");
            hexInput.Text = "#000000";

            await TestSupport.HeadlessUiWait.UntilAsync(() => viewModel.HasPreview && !viewModel.IsBusy, "typed color preview is ready");
            Assert.False(viewModel.CanApply);
            Assert.True(viewModel.CanRemoveColor);

            var removeColor = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button => Equals(button.Content, "Remove color"));
            removeColor.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await TestSupport.HeadlessUiWait.UntilAsync(() => viewModel.StagedRemovalCount == 1 && !viewModel.IsBusy, "color removal is staged in the editor");
            Assert.True(window.IsVisible);

            var apply = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button => Equals(button.Content, "Apply"));
            apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await TestSupport.HeadlessUiWait.UntilAsync(() => !window.IsVisible, "edited image saves after typed hex selection");

            Assert.Equal(1, service.ApplyCalls);
            Assert.Single(service.LastParameters);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Window_BackgroundToggleRevealsCheckerboardAndDisablesColorControls()
    {
        var options = new[] { new DesignPreviewColorOption(Guid.NewGuid(), "Navy", "#000080", 0) };
        using var viewModel = new GlobalColorRemovalViewModel(
            new StubGlobalColorRemovalService(), Guid.NewGuid(), Guid.NewGuid(), "design.png", catalogPreviewColors: options);
        await viewModel.LoadAsync(TestContext.Current.CancellationToken);
        var window = new GlobalColorRemovalWindow { DataContext = viewModel };
        try
        {
            window.Show();
            window.UpdateLayout();
            var expander = Assert.Single(window.GetVisualDescendants().OfType<Expander>());
            expander.IsExpanded = true;
            window.UpdateLayout();

            var toggle = Assert.Single(window.GetVisualDescendants().OfType<CheckBox>());
            Assert.True(toggle.IsChecked);
            var backgroundSlider = Assert.Single(window.GetVisualDescendants().OfType<Slider>(), slider =>
                AutomationProperties.GetName(slider) == "Preview background red");
            Assert.True(backgroundSlider.IsEffectivelyEnabled);
            var surface = Assert.Single(window.GetVisualDescendants().OfType<ArtworkCheckerboardSurface>());
            Assert.NotNull(surface.BackgroundColor);

            toggle.IsChecked = false;
            window.UpdateLayout();
            Assert.Null(surface.BackgroundColor);
            Assert.False(backgroundSlider.IsEffectivelyEnabled);
            Assert.False(viewModel.IsDirty);
            Assert.False(viewModel.CanApply);

            toggle.IsChecked = true;
            window.UpdateLayout();
            Assert.Equal(Avalonia.Media.Color.FromRgb(255, 255, 255), surface.BackgroundColor);
            Assert.True(backgroundSlider.IsEffectivelyEnabled);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Window_ShowsHelpfulMessageWhenOfferingHasNoColorOptions()
    {
        using var viewModel = new GlobalColorRemovalViewModel(
            new StubGlobalColorRemovalService(), Guid.NewGuid(), Guid.NewGuid(), "design.png");
        await viewModel.LoadAsync(TestContext.Current.CancellationToken);
        var window = new GlobalColorRemovalWindow { DataContext = viewModel };
        try
        {
            window.Show();
            window.UpdateLayout();
            var expander = Assert.Single(window.GetVisualDescendants().OfType<Expander>());
            expander.IsExpanded = true;
            window.UpdateLayout();

            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), text =>
                text.IsVisible && text.Text == "No catalog colors are available for this Offering.");
            Assert.True(viewModel.IsPreviewBackgroundEnabled);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Window_RoutedPointerMovesBoundsAndCtrlClickSelectsColor()
    {
        var service = new StubGlobalColorRemovalService();
        using var viewModel = new GlobalColorRemovalViewModel(service, Guid.NewGuid(), Guid.NewGuid(), "design.png");
        await viewModel.LoadAsync(TestContext.Current.CancellationToken);
        var window = new GlobalColorRemovalWindow { DataContext = viewModel };
        try
        {
            window.Show();
            window.UpdateLayout();
            var surface = Assert.Single(window.GetVisualDescendants().OfType<ArtworkAdjustmentSurface>());
            var center = surface.TranslatePoint(new Avalonia.Point(surface.Bounds.Width / 2, surface.Bounds.Height / 2), window);
            Assert.NotNull(center);

            HeadlessWindowExtensions.MouseDown(window, center!.Value, MouseButton.Left, RawInputModifiers.None);
            HeadlessWindowExtensions.MouseUp(window, center.Value, MouseButton.Left, RawInputModifiers.None);

            await TestSupport.HeadlessUiWait.UntilAsync(() => service.SampleCalls == 1, "plain click samples image color");
            await TestSupport.HeadlessUiWait.UntilAsync(() => viewModel.HasPreview, "sampled color preview is ready");
            await TestSupport.HeadlessUiWait.UntilAsync(() => !viewModel.IsBusy, "sampled color preview finishes");
            Assert.True(viewModel.HasPickedColor);

            var movedFrom = surface.TranslatePoint(new Avalonia.Point(surface.Bounds.Width / 2, surface.Bounds.Height / 2), window);
            Assert.NotNull(movedFrom);
            HeadlessWindowExtensions.MouseDown(window, movedFrom!.Value, MouseButton.Left, RawInputModifiers.None);
            HeadlessWindowExtensions.MouseMove(window, new Avalonia.Point(movedFrom.Value.X + 20, movedFrom.Value.Y), RawInputModifiers.None);
            HeadlessWindowExtensions.MouseUp(window, new Avalonia.Point(movedFrom.Value.X + 20, movedFrom.Value.Y), MouseButton.Left, RawInputModifiers.None);

            Assert.True(viewModel.IsPlacementDirty);
            Assert.True(viewModel.CanApply);

            var cancel = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button => Equals(button.Content, "Cancel"));
            cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ClosingWindow_CancelsInProgressApply()
    {
        var service = new StubGlobalColorRemovalService { BlockApply = true };
        using var viewModel = new GlobalColorRemovalViewModel(service, Guid.NewGuid(), Guid.NewGuid(), "design.png");
        await viewModel.LoadAsync(TestContext.Current.CancellationToken);
        viewModel.PickedColorHex = "#000000";
        await viewModel.UseHexColorAsync(TestContext.Current.CancellationToken);
        await viewModel.StageRemovalAsync(TestContext.Current.CancellationToken);

        var window = new GlobalColorRemovalWindow { DataContext = viewModel };
        try
        {
            window.Show();
            var applyTask = viewModel.ApplyAsync(TestContext.Current.CancellationToken);
            await service.ApplyStarted.Task.WaitAsync(TestContext.Current.CancellationToken);

            window.Close();

            var result = await applyTask;
            Assert.False(result.Succeeded);
            Assert.True(service.LastApplyToken.IsCancellationRequested);
            Assert.Contains("cancelled", viewModel.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void DesignSlot_DisablesColorRemovalWithValidationReason()
    {
        var slot = new DesignSlotViewModel(
            new DesignSlotSummary(Guid.NewGuid(), "Reference", Guid.NewGuid(), null, false, true, true),
            isReadOnly: false);

        slot.SetColorRemovalAvailability(false, "Global color removal is unavailable for this image. The selected file is not a supported raster image.");

        Assert.False(slot.CanRemoveColor);
        Assert.Contains("supported raster image", slot.ColorRemovalAvailabilityMessage, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class StubGlobalColorRemovalService : IGlobalColorRemovalService
    {
        public int PreviewCalls { get; private set; }
        public int SampleCalls { get; private set; }
        public int ApplyCalls { get; private set; }
        public int RenderDraftCalls { get; private set; }
        public int PreviewMatchedPixelCount { get; init; } = 1;
        public int PreviewVisiblePixelCount { get; init; } = 2;
        public double LastTolerance { get; private set; }
        public IReadOnlyList<GlobalColorRemovalParameters> LastParameters { get; private set; } = [];
        public ArtworkPixelRectangle? LastTargetBounds { get; private set; }
        public bool BlockApply { get; init; }
        public TaskCompletionSource<bool> ApplyStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public CancellationToken LastApplyToken { get; private set; }

        public Task<GlobalColorRemovalAvailabilityResult> CheckAvailabilityAsync(Guid itemId, Guid assetId, CancellationToken cancellationToken = default) =>
            Task.FromResult(GlobalColorRemovalAvailabilityResult.Success());

        public Task<GlobalColorRemovalSourceResult> OpenSourcePreviewAsync(Guid itemId, Guid assetId, CancellationToken cancellationToken = default) =>
            Task.FromResult(GlobalColorRemovalSourceResult.Success(assetId, "design.png", PngBytes()));

        public Task<ArtworkInspectionResult> InspectArtworkAsync(Guid itemId, Guid assetId, CancellationToken cancellationToken = default) =>
            Task.FromResult(ArtworkInspectionResult.Success(assetId, "design.png", PngBytes(), new ArtworkImageInspection(1, 1, new ArtworkPixelRectangle(0, 0, 1, 1))));

        public Task<GlobalColorRemovalSampleResult> SampleColorAsync(Guid itemId, Guid assetId, int x, int y, CancellationToken cancellationToken = default) =>
            SampleColorCore();

        public Task<GlobalColorRemovalSampleResult> SampleDraftColorAsync(Guid itemId, Guid assetId, int x, int y, IReadOnlyList<GlobalColorRemovalParameters> stagedParameters, CancellationToken cancellationToken = default) =>
            SampleColorCore();

        private Task<GlobalColorRemovalSampleResult> SampleColorCore()
        {
            SampleCalls++;
            return Task.FromResult(GlobalColorRemovalSampleResult.Success(new GlobalColorRemovalColor(0, 0, 0)));
        }

        public Task<GlobalColorRemovalPreviewResult> PreviewAsync(Guid itemId, Guid assetId, GlobalColorRemovalParameters parameters, CancellationToken cancellationToken = default)
        {
            PreviewCalls++;
            LastTolerance = parameters.Tolerance;
            return Task.FromResult(GlobalColorRemovalPreviewResult.Success(new GlobalColorRemovalRasterPreview(PngBytes(), 1, 1, 1, 2)));
        }

        public Task<GlobalColorRemovalPreviewResult> PreviewDraftAsync(Guid itemId, Guid assetId, IReadOnlyList<GlobalColorRemovalParameters> stagedParameters, GlobalColorRemovalParameters parameters, CancellationToken cancellationToken = default)
        {
            PreviewCalls++;
            LastTolerance = parameters.Tolerance;
            return Task.FromResult(GlobalColorRemovalPreviewResult.Success(new GlobalColorRemovalRasterPreview(PngBytes(), 1, 1, PreviewMatchedPixelCount, PreviewVisiblePixelCount)));
        }

        public Task<GlobalColorRemovalSourceResult> RenderDraftAsync(Guid itemId, Guid assetId, IReadOnlyList<GlobalColorRemovalParameters> stagedParameters, CancellationToken cancellationToken = default)
        {
            RenderDraftCalls++;
            return Task.FromResult(GlobalColorRemovalSourceResult.Success(assetId, "design.png", PngBytes()));
        }

        public Task<GlobalColorRemovalApplyResult> ApplyAsync(Guid itemId, Guid assetId, GlobalColorRemovalParameters parameters, CancellationToken cancellationToken = default)
        {
            ApplyCalls++;
            LastApplyToken = cancellationToken;
            return ApplyCoreAsync(cancellationToken);
        }

        public Task<GlobalColorRemovalApplyResult> ApplyEditsAsync(Guid itemId, Guid assetId, IReadOnlyList<GlobalColorRemovalParameters> parameters, ArtworkPixelRectangle? targetBounds, CancellationToken cancellationToken = default)
        {
            ApplyCalls++;
            LastParameters = parameters;
            LastTargetBounds = targetBounds;
            LastApplyToken = cancellationToken;
            return ApplyCoreAsync(cancellationToken);
        }

        private async Task<GlobalColorRemovalApplyResult> ApplyCoreAsync(CancellationToken cancellationToken)
        {
            if (BlockApply)
            {
                ApplyStarted.TrySetResult(true);
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }

            return GlobalColorRemovalApplyResult.Success(
                new GlobalColorRemovalDerivedAsset(Guid.NewGuid(), "derived.png", "assets/derived.png"),
                1);
        }

        private static byte[] PngBytes()
        {
            using var image = new Image<Rgba32>(Configuration.Default, 1, 1, new Rgba32(0, 0, 0, 255));
            using var stream = new MemoryStream();
            image.SaveAsPng(stream);
            stream.Position = 0;
            return stream.ToArray();
        }
    }
}
