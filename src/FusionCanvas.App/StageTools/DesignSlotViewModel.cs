using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Avalonia.Media.Imaging;
using FusionCanvas.App.DocumentWindow;
using FusionCanvas.Application.ContentRisk;
using FusionCanvas.Application.DesignFiles;
using FusionCanvas.Domain.ContentRisk;
using FusionCanvas.Domain.Products;

namespace FusionCanvas.App.StageTools;

public sealed class DesignSlotViewModel : INotifyPropertyChanged, IDisposable
{
    private bool _isBusy;
    private bool _canRemoveColor;
    private string? _colorRemovalUnavailableReason;
    private Bitmap? _thumbnail;

    public DesignSlotViewModel(DesignSlotSummary summary, bool isReadOnly, Guid? variantRowId = null)
    {
        DesignAreaId = summary.DesignAreaId;
        VariantRowId = variantRowId;
        AreaName = summary.AreaName;
        Position = summary.Position;
        DecorationMethod = summary.DecorationMethod;
        Width = summary.Width;
        Height = summary.Height;
        AssetId = summary.AssetId;
        ThumbnailPath = summary.ThumbnailPath;
        IsMissing = summary.IsMissing;
        CanPreview = summary.CanPreview;
        CanExport = summary.CanExport;
        _canRemoveColor = HasImage && !IsMissing && summary.CanPreview && !isReadOnly;
        IsGenerated = summary.IsGenerated;
        ArtworkWarning = summary.ArtworkWarning;
        ContentRiskReview = summary.ContentRiskReview;
        IsReadOnly = isReadOnly;
        ToggleContentRiskDetailsCommand = new RelayCommand(_ =>
        {
            IsContentRiskDetailsExpanded = !IsContentRiskDetailsExpanded;
            OnPropertyChanged(nameof(IsContentRiskDetailsExpanded));
        });

        if (summary.ThumbnailPath is not null && File.Exists(summary.ThumbnailPath))
        {
            _thumbnail = new Bitmap(summary.ThumbnailPath);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public Guid DesignAreaId { get; }
    public Guid? VariantRowId { get; }
    public string AreaName { get; }
    public string? Position { get; }
    public string? DecorationMethod { get; }
    public int? Width { get; }
    public int? Height { get; }
    public string PlaceholderDetails => string.Join(" · ", new[]
    {
        Position,
        DecorationMethod,
        Width is int width && Height is int height ? $"{width}×{height}px" : null
    }.Where(value => !string.IsNullOrWhiteSpace(value)));
    public Guid? AssetId { get; }
    public string? ThumbnailPath { get; }
    public bool IsMissing { get; }
    public bool CanPreview { get; }
    public bool CanExport { get; }
    public bool IsReadOnly { get; }
    public bool CanRemoveColor => _canRemoveColor;
    public string ColorRemovalAvailabilityMessage => CanRemoveColor
        ? "Edit"
        : _colorRemovalUnavailableReason ?? "Global color removal is unavailable for this image.";
    public bool IsGenerated { get; }
    public string? ArtworkWarning { get; }
    public ContentRiskReview? ContentRiskReview { get; }
    public bool HasImage => AssetId is not null;
    public bool ShowsContentRiskWarning => HasImage;
    public bool IsContentRiskDetailsExpanded { get; private set; }
    public string ContentRiskWarningText =>
        ContentRiskWarningProjection.For(ContentRiskReview is null ? null : [ContentRiskReview]).Summary;
    public string ContentRiskDetailsText =>
        ContentRiskWarningProjection.For(ContentRiskReview is null ? null : [ContentRiskReview]).Details;
    public ICommand ToggleContentRiskDetailsCommand { get; }
    public string ArtworkUploadActionText => HasImage ? "Replace artwork..." : "Browse artwork...";
    public string ArtworkUploadAccessibleName => HasImage
        ? $"Replace final design artwork in {AreaName}"
        : $"Browse for final design artwork for {AreaName}";
    public string ArtworkPreviewAccessibleName => $"Enlarge final design artwork in {AreaName}";

    /// <summary>Bitmap for thumbnail display. May be null when the managed file is missing.</summary>
    public Bitmap? Thumbnail => _thumbnail;

    public void SetColorRemovalAvailability(bool available, string? reason = null)
    {
        var nextReason = available ? null : reason;
        if (_canRemoveColor == available && string.Equals(_colorRemovalUnavailableReason, nextReason, StringComparison.Ordinal))
        {
            return;
        }

        _canRemoveColor = available;
        _colorRemovalUnavailableReason = nextReason;
        OnPropertyChanged(nameof(CanRemoveColor));
        OnPropertyChanged(nameof(ColorRemovalAvailabilityMessage));
    }

        public bool IsBusy
    {
        get => _isBusy;
        set { _isBusy = value; OnPropertyChanged(); }
    }

    public void Dispose()
    {
        var bmp = Interlocked.Exchange(ref _thumbnail, null);
        bmp?.Dispose();
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
