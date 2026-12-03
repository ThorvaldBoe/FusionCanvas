using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Media.Imaging;
using Avalonia.Media;
using FusionCanvas.Application.DesignFiles;

namespace FusionCanvas.App.StageTools;

public sealed class GlobalColorRemovalViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly IGlobalColorRemovalService _service;
    private readonly Guid _itemId;
    private readonly Guid _assetId;
    private readonly CancellationTokenSource _lifetimeCts = new();
    private readonly List<GlobalColorRemovalParameters> _stagedRemovals = [];
    private CancellationTokenSource? _previewCts;
    private CancellationTokenSource? _applyCts;
    private Stream? _sourceStream;
    private Stream? _overlayStream;
    private Bitmap? _sourceBitmap;
    private Bitmap? _overlayBitmap;
    private GlobalColorRemovalColor? _pickedColor;
    private string _pickedColorHex = string.Empty;
    private double _tolerancePercent;
    private bool _isBusy;
    private string? _errorMessage;
    private GlobalColorRemovalRasterPreview? _preview;
    private ArtworkPixelRectangle? _sourceBounds;
    private ArtworkPixelRectangle? _draftBounds;
    private bool _placementDirty;
    private Color _selectedPreviewBackgroundColor = Color.FromRgb(255, 255, 255);
    private bool _isPreviewBackgroundEnabled = true;
    private double _backgroundRed = 255;
    private double _backgroundGreen = 255;
    private double _backgroundBlue = 255;
    private long _previewGeneration;
    private bool _disposed;

    public GlobalColorRemovalViewModel(
        IGlobalColorRemovalService service,
        Guid itemId,
        Guid assetId,
        string sourceName,
        bool isReadOnly = false,
        IReadOnlyList<DesignPreviewColorOption>? catalogPreviewColors = null)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _itemId = itemId;
        _assetId = assetId;
        SourceName = string.IsNullOrWhiteSpace(sourceName) ? "Selected image" : sourceName;
        IsReadOnly = isReadOnly;
        CatalogPreviewColors = new ObservableCollection<PreviewBackgroundColorOptionViewModel>(
            (catalogPreviewColors ?? []).Select(value => new PreviewBackgroundColorOptionViewModel(value)));
        QuickPreviewColors = new ObservableCollection<PreviewBackgroundColorOptionViewModel>(
        [
            new("Black", "#000000"),
            new("White", "#FFFFFF"),
            new("Dark blue", "#1E3A8A"),
            new("Dark green", "#166534"),
            new("Dark red", "#991B1B")
        ]);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public event EventHandler<GlobalColorRemovalApplyResult>? Applied;

    public string SourceName { get; }

    public bool IsReadOnly { get; }

    public Bitmap? SourceBitmap
    {
        get => _sourceBitmap;
        private set
        {
            if (ReferenceEquals(_sourceBitmap, value))
            {
                return;
            }

            _sourceBitmap?.Dispose();
            _sourceBitmap = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayBitmap));
        }
    }

    public Bitmap? OverlayBitmap
    {
        get => _overlayBitmap;
        private set
        {
            if (ReferenceEquals(_overlayBitmap, value))
            {
                return;
            }

            _overlayBitmap?.Dispose();
            _overlayBitmap = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayBitmap));
        }
    }

    public Bitmap? DisplayBitmap => OverlayBitmap ?? SourceBitmap;

    public ObservableCollection<PreviewBackgroundColorOptionViewModel> CatalogPreviewColors { get; }

    public ObservableCollection<PreviewBackgroundColorOptionViewModel> QuickPreviewColors { get; }

    public bool HasCatalogPreviewColors => CatalogPreviewColors.Count > 0;

    public bool HasNoCatalogPreviewColors => CatalogPreviewColors.Count == 0;

    public bool IsPreviewBackgroundEnabled
    {
        get => _isPreviewBackgroundEnabled;
        set
        {
            if (_isPreviewBackgroundEnabled == value) return;
            _isPreviewBackgroundEnabled = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PreviewBackgroundColor));
            OnPropertyChanged(nameof(PreviewBackgroundHex));
        }
    }

    public Color? PreviewBackgroundColor => IsPreviewBackgroundEnabled ? _selectedPreviewBackgroundColor : null;

    public string PreviewBackgroundHex => IsPreviewBackgroundEnabled
        ? $"#{_selectedPreviewBackgroundColor.R:X2}{_selectedPreviewBackgroundColor.G:X2}{_selectedPreviewBackgroundColor.B:X2}"
        : "Transparent canvas";

    public double BackgroundRed { get => _backgroundRed; set => SetBackgroundComponent(ref _backgroundRed, value, nameof(BackgroundRed)); }
    public double BackgroundGreen { get => _backgroundGreen; set => SetBackgroundComponent(ref _backgroundGreen, value, nameof(BackgroundGreen)); }
    public double BackgroundBlue { get => _backgroundBlue; set => SetBackgroundComponent(ref _backgroundBlue, value, nameof(BackgroundBlue)); }

    public ArtworkPixelRectangle? SourceBounds => _sourceBounds;

    public ArtworkPixelRectangle? DraftBounds => _draftBounds;

    public bool HasVisibleArtwork => _sourceBounds is not null;

    public bool IsPlacementDirty => _placementDirty;

    public bool IsDirty => _stagedRemovals.Count > 0 || IsPlacementDirty;

    public int StagedRemovalCount => _stagedRemovals.Count;

    public bool IsArtworkAdjustmentEnabled => HasVisibleArtwork && !IsReadOnly;

    public string PickedColorHex
    {
        get => _pickedColorHex;
        set
        {
            var normalized = value ?? string.Empty;
            if (string.Equals(_pickedColorHex, normalized, StringComparison.Ordinal))
            {
                return;
            }

            _pickedColorHex = normalized;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanUseHexColor));
            OnPropertyChanged(nameof(CanRemoveColor));
            if (GlobalColorRemovalColor.TryParse(normalized, out var color))
            {
                SetPickedColor(color, updateText: false);
            }
            else if (_pickedColor is not null)
            {
                _pickedColor = null;
                ClearColorPreview();
                OnPropertyChanged(nameof(HasPickedColor));
                OnPropertyChanged(nameof(WarningMessage));
                OnPropertyChanged(nameof(StatusMessage));
                OnPropertyChanged(nameof(CanApply));
                OnPropertyChanged(nameof(CanRemoveColor));
                OnPropertyChanged(nameof(IsDirty));
            }
            else
            {
                CancelPendingPreview();
            }
        }
    }

    public bool CanUseHexColor => GlobalColorRemovalColor.TryParse(PickedColorHex, out _)
        && !IsBusy
        && !IsReadOnly;

    public double TolerancePercent
    {
        get => _tolerancePercent;
        set
        {
            var normalized = Math.Clamp(value, 0, 100);
            if (Math.Abs(_tolerancePercent - normalized) < 0.001)
            {
                return;
            }

            _tolerancePercent = normalized;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanRemoveColor));
            QueuePreviewRefresh();
        }
    }

    public bool HasPickedColor => _pickedColor is not null;

    public bool HasPreview => _preview is not null;

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (_isBusy == value)
            {
                return;
            }

            _isBusy = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanApply));
            OnPropertyChanged(nameof(CanUseHexColor));
            OnPropertyChanged(nameof(CanRemoveColor));
        }
    }

    public bool CanApply => !IsReadOnly && !IsBusy
        && (!IsPlacementDirty || DraftBoundsIntersectCanvas())
        && (_stagedRemovals.Count > 0 || IsPlacementDirty);

    public bool CanRemoveColor => !IsReadOnly && !IsBusy && HasValidColorPreview;

    private bool HasValidColorPreview => _pickedColor is not null
        && _preview is { HasMatches: true, LeavesVisibleArtwork: true };

    public int MatchedPixelCount => _preview?.MatchedPixelCount ?? 0;

    public int VisiblePixelCount => _preview?.VisiblePixelCount ?? 0;

    public string StatusMessage
    {
        get
        {
            if (IsBusy)
            {
                return "Updating the removal preview…";
            }

            if (!HasVisibleArtwork)
            {
                return "No visible artwork was found in this image.";
            }

            if (IsPlacementDirty && !DraftBoundsIntersectCanvas())
            {
                return "The artwork is outside the image canvas. Move it back before applying.";
            }

            if (!HasPickedColor)
            {
                if (_stagedRemovals.Count > 0)
                    return $"{_stagedRemovals.Count} color removal{(_stagedRemovals.Count == 1 ? "" : "s")} staged. Pick another color or apply the draft.";

                return IsPlacementDirty
                    ? "Artwork placement changed. Apply to save the edit, or choose a color to remove."
                    : "Drag the blue bounds to move or scale the artwork. Ctrl-click a visible pixel or enter a hex color to remove it.";
            }

            if (_preview is null)
            {
                return "Preparing the removal preview for the selected color…";
            }

            if (!_preview.HasMatches)
            {
                return "No visible pixels match the selected color and tolerance.";
            }

            if (!_preview.LeavesVisibleArtwork)
            {
                return "This tolerance would remove all visible artwork. Reduce it before applying.";
            }

            return $"{_preview.MatchedPixelCount:N0} of {_preview.VisiblePixelCount:N0} visible pixels will become transparent.";
        }
    }

    public string WarningMessage => HasPickedColor
        ? "Global removal affects matching colors everywhere, including artwork details and shadows."
        : string.Empty;

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (string.Equals(_errorMessage, value, StringComparison.Ordinal))
            {
                return;
            }

            _errorMessage = value;
            OnPropertyChanged();
        }
    }

    public async Task<GlobalColorRemovalSourceResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        var result = await _service.OpenSourcePreviewAsync(_itemId, _assetId, cancellationToken).ConfigureAwait(true);
        if (!result.Succeeded || result.Content is null)
        {
            ErrorMessage = result.Error;
            return result;
        }

        try
        {
            ReplaceSourceBitmap(result.Content);
            var inspection = await _service.InspectArtworkAsync(_itemId, _assetId, cancellationToken).ConfigureAwait(true);
            if (!inspection.Succeeded || inspection.Inspection is null)
            {
                ErrorMessage = inspection.Error;
                return GlobalColorRemovalSourceResult.Failure(inspection.Error ?? "The artwork bounds could not be inspected.");
            }

            _sourceBounds = inspection.Inspection.VisibleBounds;
            _draftBounds = _sourceBounds;
            _placementDirty = false;
            OnPropertyChanged(nameof(SourceBounds));
            OnPropertyChanged(nameof(DraftBounds));
            OnPropertyChanged(nameof(HasVisibleArtwork));
            OnPropertyChanged(nameof(IsArtworkAdjustmentEnabled));
            OnPropertyChanged(nameof(IsPlacementDirty));
            OnPropertyChanged(nameof(CanApply));
            OnPropertyChanged(nameof(StatusMessage));
            ErrorMessage = null;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ErrorMessage = $"The selected image could not be displayed. {exception.Message}";
            return GlobalColorRemovalSourceResult.Failure(ErrorMessage);
        }

        return result;
    }

    public async Task PickColorAtAsync(int x, int y, CancellationToken cancellationToken = default)
    {
        if (IsReadOnly || IsBusy)
        {
            return;
        }

        var result = await _service.SampleDraftColorAsync(_itemId, _assetId, x, y, _stagedRemovals.ToArray(), cancellationToken).ConfigureAwait(true);
        if (!result.Succeeded || result.Color is not { } color)
        {
            ErrorMessage = result.Error;
            return;
        }

        SetPickedColor(color);
        await RefreshPreviewAsync(debounce: false, cancellationToken).ConfigureAwait(true);
    }

    public async Task UseHexColorAsync(CancellationToken cancellationToken = default)
    {
        if (IsReadOnly || IsBusy)
        {
            return;
        }

        if (!GlobalColorRemovalColor.TryParse(PickedColorHex, out var color))
        {
            ErrorMessage = "Enter a color in #RRGGBB format.";
            return;
        }

        SetPickedColor(color);
        await RefreshPreviewAsync(debounce: false, cancellationToken).ConfigureAwait(true);
    }

    public async Task<GlobalColorRemovalApplyResult> ApplyAsync(CancellationToken cancellationToken = default)
    {
        if (!CanApply)
        {
            return GlobalColorRemovalApplyResult.Failure(StatusMessage);
        }

        var applyCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetimeCts.Token);
        _applyCts = applyCts;
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var result = await _service.ApplyEditsAsync(
                _itemId,
                _assetId,
                _stagedRemovals.ToArray(),
                IsPlacementDirty ? _draftBounds : null,
                applyCts.Token).ConfigureAwait(true);
            if (!result.Succeeded)
            {
                ErrorMessage = result.Error;
                return result;
            }

            Applied?.Invoke(this, result);
            _placementDirty = false;
            OnPropertyChanged(nameof(IsPlacementDirty));
            OnPropertyChanged(nameof(IsDirty));
            return result;
        }
        catch (OperationCanceledException) when (applyCts.IsCancellationRequested)
        {
            ErrorMessage = "The image edit was cancelled.";
            return GlobalColorRemovalApplyResult.Failure(ErrorMessage);
        }
        catch (Exception exception)
        {
            ErrorMessage = $"The image edit failed. {exception.Message}";
            return GlobalColorRemovalApplyResult.Failure(ErrorMessage);
        }
        finally
        {
            if (ReferenceEquals(_applyCts, applyCts))
            {
                _applyCts = null;
            }

            applyCts.Dispose();
            IsBusy = false;
        }
    }

    public void UpdateArtworkAdjustmentBounds(ArtworkPixelRectangle bounds)
    {
        if (IsReadOnly || IsBusy || !HasVisibleArtwork || !bounds.IsFinitePositive)
            return;

        _draftBounds = bounds;
        _placementDirty = bounds != _sourceBounds;
        OnPropertyChanged(nameof(DraftBounds));
        OnPropertyChanged(nameof(IsPlacementDirty));
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(CanApply));
        OnPropertyChanged(nameof(StatusMessage));
    }

    public void SelectCatalogPreviewColor(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return;
        try
        {
            SetPreviewBackgroundColor(Color.Parse(hex));
        }
        catch (FormatException)
        {
            ErrorMessage = "This catalog color does not have a usable RGB display value.";
        }
    }

    public void SelectQuickPreviewColor(string hex) => SelectCatalogPreviewColor(hex);

    public async Task StageRemovalAsync(CancellationToken cancellationToken = default)
    {
        if (!CanRemoveColor || _pickedColor is not { } color)
            return;

        var parameters = new GlobalColorRemovalParameters(color, _tolerancePercent / 100d);
        var proposedRemovals = _stagedRemovals.Append(parameters).ToArray();
        var operationCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetimeCts.Token);
        _applyCts = operationCts;
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var result = await _service.RenderDraftAsync(
                _itemId,
                _assetId,
                proposedRemovals,
                operationCts.Token).ConfigureAwait(true);
            if (!result.Succeeded || result.Content is null)
            {
                ErrorMessage = result.Error;
                return;
            }

            _stagedRemovals.Add(parameters);
            ReplaceSourceBitmap(result.Content);
            _pickedColor = null;
            _pickedColorHex = string.Empty;
            ClearColorPreview();
            OnPropertyChanged(nameof(PickedColorHex));
            OnPropertyChanged(nameof(CanUseHexColor));
            OnPropertyChanged(nameof(HasPickedColor));
            OnPropertyChanged(nameof(WarningMessage));
            OnPropertyChanged(nameof(StagedRemovalCount));
            OnPropertyChanged(nameof(IsDirty));
            OnPropertyChanged(nameof(CanApply));
            OnPropertyChanged(nameof(CanRemoveColor));
            OnPropertyChanged(nameof(StatusMessage));
        }
        catch (OperationCanceledException) when (operationCts.IsCancellationRequested)
        {
            ErrorMessage = "The color removal was cancelled.";
        }
        catch (Exception exception)
        {
            ErrorMessage = $"The color removal could not be staged. {exception.Message}";
        }
        finally
        {
            if (ReferenceEquals(_applyCts, operationCts))
                _applyCts = null;
            operationCts.Dispose();
            IsBusy = false;
        }
    }

    private void SetBackgroundComponent(ref double component, double value, string propertyName)
    {
        var normalized = Math.Clamp(Math.Round(value, MidpointRounding.AwayFromZero), 0, 255);
        if (Math.Abs(component - normalized) < 0.001) return;
        component = normalized;
        OnPropertyChanged(propertyName);
        SetPreviewBackgroundColor(Color.FromRgb((byte)_backgroundRed, (byte)_backgroundGreen, (byte)_backgroundBlue));
    }

    private void SetPreviewBackgroundColor(Color color)
    {
        color = Color.FromRgb(color.R, color.G, color.B);
        if (_selectedPreviewBackgroundColor != color)
        {
            _selectedPreviewBackgroundColor = color;
            if (IsPreviewBackgroundEnabled)
                OnPropertyChanged(nameof(PreviewBackgroundColor));
            OnPropertyChanged(nameof(PreviewBackgroundHex));
        }

        _backgroundRed = color.R;
        _backgroundGreen = color.G;
        _backgroundBlue = color.B;
        OnPropertyChanged(nameof(BackgroundRed));
        OnPropertyChanged(nameof(BackgroundGreen));
        OnPropertyChanged(nameof(BackgroundBlue));
        foreach (var option in CatalogPreviewColors)
            option.SetSelected(HasSameRgb(option.Hex, color));
        foreach (var option in QuickPreviewColors)
            option.SetSelected(HasSameRgb(option.Hex, color));
    }

    private static bool HasSameRgb(string? hex, Color color)
    {
        if (string.IsNullOrWhiteSpace(hex)) return false;
        try
        {
            var candidate = Color.Parse(hex);
            return candidate.R == color.R && candidate.G == color.G && candidate.B == color.B;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public void Cancel()
    {
        _previewCts?.Cancel();
        _applyCts?.Cancel();
        ErrorMessage = null;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _previewCts?.Cancel();
        _previewCts?.Dispose();
        _applyCts?.Cancel();
        _lifetimeCts.Cancel();
        _lifetimeCts.Dispose();
        OverlayBitmap = null;
        SourceBitmap = null;
        _overlayStream?.Dispose();
        _overlayStream = null;
        _sourceStream?.Dispose();
        _sourceStream = null;
    }

    private void SetPickedColor(GlobalColorRemovalColor color)
    {
        SetPickedColor(color, updateText: true);
    }

    private void SetPickedColor(GlobalColorRemovalColor color, bool updateText)
    {
        var colorChanged = _pickedColor != color;
        _pickedColor = color;
        var normalizedHex = color.ToHex();
        if (updateText && !string.Equals(_pickedColorHex, normalizedHex, StringComparison.Ordinal))
        {
            _pickedColorHex = normalizedHex;
            OnPropertyChanged(nameof(PickedColorHex));
            OnPropertyChanged(nameof(CanUseHexColor));
        }

        if (colorChanged)
        {
            ClearColorPreview();
            QueuePreviewRefresh();
        }

        ErrorMessage = null;
        OnPropertyChanged(nameof(HasPickedColor));
        OnPropertyChanged(nameof(WarningMessage));
        OnPropertyChanged(nameof(StatusMessage));
        OnPropertyChanged(nameof(CanApply));
        OnPropertyChanged(nameof(CanRemoveColor));
        OnPropertyChanged(nameof(IsDirty));
    }

    private void QueuePreviewRefresh()
    {
        if (_pickedColor is null || _disposed)
        {
            return;
        }

        ClearColorPreview();
        _ = RefreshPreviewAsync(debounce: true, _lifetimeCts.Token);
    }

    private void ClearColorPreview()
    {
        CancelPendingPreview();
        _preview = null;
        OverlayBitmap = null;
        OnPropertyChanged(nameof(HasPreview));
        OnPropertyChanged(nameof(MatchedPixelCount));
        OnPropertyChanged(nameof(VisiblePixelCount));
        OnPropertyChanged(nameof(StatusMessage));
        OnPropertyChanged(nameof(CanApply));
        OnPropertyChanged(nameof(CanRemoveColor));
    }

    private void CancelPendingPreview()
    {
        _previewCts?.Cancel();
        Interlocked.Increment(ref _previewGeneration);
        IsBusy = _applyCts is not null;
    }

    private async Task RefreshPreviewAsync(bool debounce, CancellationToken cancellationToken)
    {
        if (_pickedColor is not { } color || _disposed)
        {
            return;
        }

        _previewCts?.Cancel();
        _previewCts?.Dispose();
        _previewCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetimeCts.Token);
        var operationToken = _previewCts.Token;
        var generation = Interlocked.Increment(ref _previewGeneration);
        if (debounce)
        {
            try
            {
                await Task.Delay(100, operationToken).ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        IsBusy = true;
        try
        {
            var result = await _service.PreviewDraftAsync(
                _itemId,
                _assetId,
                _stagedRemovals.ToArray(),
                new GlobalColorRemovalParameters(color, _tolerancePercent / 100d),
                operationToken).ConfigureAwait(true);
            if (generation != Volatile.Read(ref _previewGeneration) || operationToken.IsCancellationRequested)
            {
                return;
            }

            if (!result.Succeeded || result.Preview is null)
            {
                ErrorMessage = result.Error;
                return;
            }

            ReplaceOverlayBitmap(result.Preview.OverlayPng);
            _preview = result.Preview;
            ErrorMessage = null;
            OnPropertyChanged(nameof(HasPreview));
            OnPropertyChanged(nameof(MatchedPixelCount));
            OnPropertyChanged(nameof(VisiblePixelCount));
            OnPropertyChanged(nameof(StatusMessage));
            OnPropertyChanged(nameof(CanApply));
            OnPropertyChanged(nameof(CanRemoveColor));
        }
        catch (OperationCanceledException)
        {
            // A newer setting or disposed editor owns the replacement preview.
        }
        catch (Exception exception)
        {
            if (generation == Volatile.Read(ref _previewGeneration))
            {
                ErrorMessage = $"The color-removal preview failed. {exception.Message}";
            }
        }
        finally
        {
            if (generation == Volatile.Read(ref _previewGeneration))
            {
                IsBusy = false;
                OnPropertyChanged(nameof(StatusMessage));
            }
        }
    }

    private void ReplaceSourceBitmap(byte[] bytes)
    {
        _sourceStream?.Dispose();
        _sourceStream = new MemoryStream(bytes, writable: false);
        SourceBitmap = new Bitmap(_sourceStream);
    }

    private void ReplaceOverlayBitmap(byte[] bytes)
    {
        _overlayStream?.Dispose();
        _overlayStream = new MemoryStream(bytes, writable: false);
        OverlayBitmap = new Bitmap(_overlayStream);
    }

    private bool DraftBoundsIntersectCanvas() =>
        _draftBounds is { } bounds
        && SourceBitmap is { } bitmap
        && bounds.X < bitmap.PixelSize.Width
        && bounds.X + bounds.Width > 0
        && bounds.Y < bitmap.PixelSize.Height
        && bounds.Y + bounds.Height > 0;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
