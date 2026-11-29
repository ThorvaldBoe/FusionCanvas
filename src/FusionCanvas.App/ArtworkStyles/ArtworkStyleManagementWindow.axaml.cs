using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using FusionCanvas.Application.ArtworkStyles;

namespace FusionCanvas.App.ArtworkStyles;

public partial class ArtworkStyleManagementWindow : Window
{
    private ArtworkStyleManagementViewModel _viewModel = null!;
    private readonly bool _closeAfterSave;
    private readonly List<string> _clipboardImageFiles = [];

    public ArtworkStyleManagementWindow() => InitializeComponent();

    public ArtworkStyleManagementWindow(IArtworkStyleManagementService service, Guid workspaceId, bool closeAfterSave = false)
        : this()
    {
        _closeAfterSave = closeAfterSave;
        _viewModel = new ArtworkStyleManagementViewModel(service, workspaceId)
        {
            PickImagesAsync = PickImagesAsync,
            PasteImageSourceAsync = PasteImageSourceAsync,
            ConfirmDeleteAsync = ConfirmDeleteAsync,
            ConfirmDiscardDraftAsync = ConfirmDiscardDraftAsync
        };
        _viewModel.Saved += (_, _) =>
        {
            CleanupClipboardImageFiles();
            if (_closeAfterSave) Close(_viewModel.SavedStyleId);
        };
        Closed += (_, _) => CleanupClipboardImageFiles();
        Closed += (_, _) => _viewModel.Dispose();
        DataContext = _viewModel;
        Opened += async (_, _) => await _viewModel.LoadAsync();
        var allowClose = false;
        Closing += (_, args) =>
        {
            if (allowClose || !_viewModel.HasUnsavedDraft) return;
            args.Cancel = true;
            _ = ConfirmCloseAsync();
        };
        async Task ConfirmCloseAsync()
        {
            if (!await ConfirmDiscardDraftAsync()) return;
            allowClose = true;
            Close(_viewModel.SavedStyleId);
        }
    }

    private async Task<IReadOnlyList<string>> PickImagesAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Choose style reference images",
            AllowMultiple = true,
            FileTypeFilter = [new FilePickerFileType("Images") { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp"] }]
        });
        return files.Select(file => file.Path.LocalPath).ToArray();
    }

    private async Task<string?> PasteImageSourceAsync()
    {
        var clipboard = Clipboard;
        if (clipboard is null) return null;
        Bitmap? bitmap = await clipboard.TryGetBitmapAsync();
        if (bitmap is null) return null;

        var path = Path.Combine(Path.GetTempPath(), $"FusionCanvas-style-reference-{Guid.NewGuid():N}.png");
        try
        {
            await using var stream = File.Create(path);
            bitmap.Save(stream);
            _clipboardImageFiles.Add(path);
            return path;
        }
        catch
        {
            TryDeleteClipboardImage(path);
            throw;
        }
        finally
        {
            bitmap.Dispose();
        }
    }

    private void CleanupClipboardImageFiles()
    {
        foreach (var path in _clipboardImageFiles) TryDeleteClipboardImage(path);
        _clipboardImageFiles.Clear();
    }

    private static void TryDeleteClipboardImage(string path)
    {
        try { File.Delete(path); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
    }

    private async Task<bool> ConfirmDeleteAsync(FusionCanvas.Domain.ArtworkStyles.ArtworkStyle style, int affectedItemCount)
    {
        var message = affectedItemCount == 0
            ? $"Delete {style.Title}? No Items currently use this style. This cannot be undone."
            : $"Delete {style.Title}? {affectedItemCount} Item(s) will switch to General. This cannot be undone.";
        var prompt = new ArtworkStyleDeleteConfirmationWindow(message);
        return await prompt.ShowDialog<bool>(this);
    }

    private async Task<bool> ConfirmDiscardDraftAsync()
    {
        var prompt = new ArtworkStyleDeleteConfirmationWindow("Discard unsaved changes? Your edits will be lost.", "Discard changes");
        return await prompt.ShowDialog<bool>(this);
    }

    private async void OnAddImages(object? sender, RoutedEventArgs e) => await _viewModel.AddImagesAsync();
    private async void OnPasteImage(object? sender, RoutedEventArgs e) => await _viewModel.PasteImageAsync();
    private async void OnPreviewReference(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ArtworkStyleReferenceViewModel reference } || !reference.CanPreview || reference.ImagePath is null)
            return;

        ReferencesList.SelectedItem = reference;
        Bitmap? image = null;
        try
        {
            image = new Bitmap(reference.ImagePath);
            var preview = new ArtworkStyleImagePreviewWindow(image);
            image = null;
            await preview.ShowDialog(this);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or InvalidOperationException)
        {
            _viewModel.ReportPreviewError($"The reference image preview could not be opened. {exception.Message}");
        }
        finally
        {
            image?.Dispose();
        }
    }
    private async void OnReferencesKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.V || (e.KeyModifiers & KeyModifiers.Control) == 0) return;
        if (await _viewModel.PasteImageAsync()) e.Handled = true;
        else if (_viewModel.HasError) e.Handled = true;
    }
    private void OnRemoveImage(object? sender, RoutedEventArgs e) => _viewModel.RemoveImage(_viewModel.SelectedReference);
    private void OnMoveImageUp(object? sender, RoutedEventArgs e) => _viewModel.MoveImage(_viewModel.SelectedReference, -1);
    private void OnMoveImageDown(object? sender, RoutedEventArgs e) => _viewModel.MoveImage(_viewModel.SelectedReference, 1);
    private void OnClose(object? sender, RoutedEventArgs e) => Close(_viewModel.SavedStyleId);
}
