using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using FusionCanvas.App.ArtworkStyles;
using FusionCanvas.App.Tests.TestSupport;
using FusionCanvas.Application.ArtworkStyles;
using FusionCanvas.Domain.ArtworkStyles;

namespace FusionCanvas.App.Tests;

public sealed class ArtworkStyleManagementWindowHeadlessTests
{
    [AvaloniaFact]
    public async Task PasteImageButtonAddsClipboardPngToDraftAndReportsEmptyClipboard()
    {
        var workspaceId = Guid.NewGuid();
        var service = new StaticArtworkStyleManagementService(new ArtworkStyleManagementState(
            workspaceId,
            [],
            new Dictionary<Guid, IReadOnlyList<ArtworkStyleReferenceState>>()));
        var window = new ArtworkStyleManagementWindow(service, workspaceId);

        try
        {
            window.Show();
            var viewModel = Assert.IsType<ArtworkStyleManagementViewModel>(window.DataContext);
            var paste = window.GetVisualDescendants().OfType<Button>()
                .Single(button => AutomationProperties.GetName(button) == "Paste style reference image");
            var references = window.GetVisualDescendants().OfType<ListBox>()
                .Single(control => AutomationProperties.GetName(control) == "Style reference images");

            viewModel.PasteImageSourceAsync = () => Task.FromResult<string?>(Path.Combine(Path.GetTempPath(), "screenshot.png"));
            paste.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await HeadlessUiWait.UntilAsync(() => references.Items.Count == 1, "clipboard image appended");
            Assert.Equal("screenshot.png", Assert.IsType<ArtworkStyleReferenceViewModel>(references.Items[0]).Name);
            Assert.True(viewModel.HasUnsavedDraft);

            viewModel.PasteImageSourceAsync = () => Task.FromResult<string?>(Path.Combine(Path.GetTempPath(), "second-screenshot.png"));
            var pasteKey = new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = Key.V,
                KeyModifiers = KeyModifiers.Control
            };
            references.RaiseEvent(pasteKey);
            await HeadlessUiWait.UntilAsync(() => references.Items.Count == 2, "Ctrl+V appends clipboard image");
            Assert.True(pasteKey.Handled);

            viewModel.PasteImageSourceAsync = () => Task.FromResult<string?>(null);
            paste.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await HeadlessUiWait.UntilAsync(() => viewModel.HasError, "empty clipboard guidance");
            Assert.Equal(2, references.Items.Count);
            Assert.Contains("does not contain an image", viewModel.Error);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ReferenceThumbnailOpensResizableFitPreviewAndMissingImageIsIdentified()
    {
        var workspaceId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var style = new ArtworkStyle(Guid.NewGuid(), workspaceId, "Screenprint", "Reduced palette", now, now);
        var pngPath = Path.Combine(Path.GetTempPath(), $"style-preview-{Guid.NewGuid():N}.png");
        File.WriteAllBytes(pngPath, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADUlEQVR4nGP4z8AAAAMBAQDJ/pLvAAAAAElFTkSuQmCC"));
        var available = new ArtworkStyleReference(Guid.NewGuid(), style.Id, "style-references/screen.png", "image/png", 0, now);
        var missing = new ArtworkStyleReference(Guid.NewGuid(), style.Id, "style-references/missing.png", "image/png", 1, now);
        var service = new StaticArtworkStyleManagementService(new ArtworkStyleManagementState(
            workspaceId,
            [style],
            new Dictionary<Guid, IReadOnlyList<ArtworkStyleReferenceState>>
            {
                [style.Id] =
                [
                    new ArtworkStyleReferenceState(available, true, pngPath),
                    new ArtworkStyleReferenceState(missing, false)
                ]
            }));
        var window = new ArtworkStyleManagementWindow(service, workspaceId);

        try
        {
            window.Show();
            var viewModel = Assert.IsType<ArtworkStyleManagementViewModel>(window.DataContext);
            await HeadlessUiWait.UntilAsync(() => viewModel.Styles.Count == 1, "style loaded");
            var stylesList = window.GetVisualDescendants().OfType<ListBox>()
                .Single(control => AutomationProperties.GetName(control) == "Artwork styles");
            stylesList.SelectedItem = style;
            await HeadlessUiWait.UntilAsync(() => viewModel.References.Count == 2, "style references loaded");

            Assert.IsType<Bitmap>(viewModel.References[0].Thumbnail);
            Assert.False(viewModel.References[1].CanPreview);
            Assert.Contains("preview unavailable", viewModel.References[1].AvailabilityLabel);

            var previewButton = window.GetVisualDescendants().OfType<Button>()
                .Single(button => AutomationProperties.GetName(button) == "Preview reference image: screen.png");
            previewButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await HeadlessUiWait.UntilAsync(
                () => window.OwnedWindows.OfType<ArtworkStyleImagePreviewWindow>().Any(),
                "reference image preview opened");

            var preview = window.OwnedWindows.OfType<ArtworkStyleImagePreviewWindow>().Single();
            var image = preview.GetVisualDescendants().OfType<Image>().Single();
            Assert.True(preview.CanResize);
            Assert.Equal(Avalonia.Media.Stretch.Uniform, image.Stretch);
            preview.Width = 520;
            preview.Height = 400;
            Assert.Equal(520d, preview.Width);
            Assert.Equal(400d, preview.Height);
            Assert.Equal(Avalonia.Media.Stretch.Uniform, image.Stretch);
            preview.Close();
        }
        finally
        {
            window.Close();
            File.Delete(pngPath);
        }
    }

    [AvaloniaFact]
    public async Task ManagerRendersWorkspaceStylesAndKeepsDraftWhenSelectionOrDeletionIsCancelled()
    {
        var workspaceId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var first = new ArtworkStyle(Guid.NewGuid(), workspaceId, "Linocut", "Bold carved shapes", now, now);
        var second = new ArtworkStyle(Guid.NewGuid(), workspaceId, "Risograph", "Grain and limited colors", now, now);
        var service = new StaticArtworkStyleManagementService(new ArtworkStyleManagementState(
            workspaceId,
            [first, second],
            new Dictionary<Guid, IReadOnlyList<ArtworkStyleReferenceState>>()));
        var window = new ArtworkStyleManagementWindow(service, workspaceId);

        try
        {
            window.Show();
            var viewModel = Assert.IsType<ArtworkStyleManagementViewModel>(window.DataContext);
            await HeadlessUiWait.UntilAsync(() => viewModel.Styles.Count == 2, "workspace styles loaded");

            var list = window.GetVisualDescendants().OfType<ListBox>()
                .Single(control => AutomationProperties.GetName(control) == "Artwork styles");
            Assert.Equal(2, list.Items.Count);
            Assert.DoesNotContain(list.Items.Cast<object>(), value => value.ToString() == "General");
            list.SelectedItem = first;
            await HeadlessUiWait.UntilAsync(() => viewModel.SelectedStyle?.Id == first.Id, "first style selected");

            var title = window.GetVisualDescendants().OfType<TextBox>()
                .Single(control => AutomationProperties.GetName(control) == "Style title");
            Assert.Equal(first.Title, title.Text);
            title.Text = "Edited but unsaved";
            await HeadlessUiWait.UntilAsync(() => viewModel.HasUnsavedDraft, "style draft becomes dirty");
            var discardPrompted = false;
            viewModel.ConfirmDiscardDraftAsync = () =>
            {
                discardPrompted = true;
                return Task.FromResult(false);
            };
            list.SelectedItem = second;
            await HeadlessUiWait.UntilAsync(() => discardPrompted, "selection change asks before discarding");
            Assert.Equal(first.Id, viewModel.SelectedStyle?.Id);
            Assert.Equal("Edited but unsaved", title.Text);

            var deletePrompted = false;
            viewModel.ConfirmDeleteAsync = (_, _) =>
            {
                deletePrompted = true;
                return Task.FromResult(false);
            };
            var delete = window.GetVisualDescendants().OfType<Button>()
                .Single(control => (control.Content as string) == "Delete style");
            delete.Command!.Execute(null);
            await HeadlessUiWait.UntilAsync(() => deletePrompted, "delete confirmation is requested");
            Assert.Equal(0, service.DeleteCalls);
            Assert.Equal(2, viewModel.Styles.Count);
            Assert.Equal(first.Id, viewModel.SelectedStyle?.Id);
        }
        finally
        {
            window.Close();
        }
    }

    private sealed class StaticArtworkStyleManagementService(ArtworkStyleManagementState state) : IArtworkStyleManagementService
    {
        public int DeleteCalls { get; private set; }
        public Task<ArtworkStyleManagementState> LoadAsync(Guid workspaceId, CancellationToken cancellationToken = default) => Task.FromResult(state);
        public Task<ArtworkStyleOperationResult> SaveAsync(Guid workspaceId, Guid? styleId, string title, string description, IReadOnlyList<ArtworkStyleImageSelection> images, CancellationToken cancellationToken = default) =>
            Task.FromResult(ArtworkStyleOperationResult.Failure("Save is not used in this view test.", state));
        public Task<ArtworkStyleOperationResult> DeleteAsync(Guid workspaceId, Guid styleId, CancellationToken cancellationToken = default)
        {
            DeleteCalls++;
            return Task.FromResult(ArtworkStyleOperationResult.Failure("Delete should not run after cancellation.", state));
        }
    }
}
