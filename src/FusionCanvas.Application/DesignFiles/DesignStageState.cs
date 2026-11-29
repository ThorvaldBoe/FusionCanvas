using FusionCanvas.Domain.Products;
using FusionCanvas.Domain.Catalog;
using FusionCanvas.Application.Catalog;
using FusionCanvas.Application.AI;
using FusionCanvas.Domain.ArtworkStyles;

namespace FusionCanvas.Application.DesignFiles;

/// <summary>Summary of a design slot assignment for the UI.</summary>
public sealed record DesignStageState(
    Guid ItemId,
    bool IsReadOnly,
    string ReadOnlyReason,
    Guid? SelectedOfferingId,
    string? SelectedOfferingName,
    FulfillmentKind? SelectedOfferingKind,
    string? SelectedOfferingProviderName,
    IReadOnlyList<FulfillmentOffering> AvailableOfferings, // filtered to item's store
    IReadOnlyList<string> AvailableColors, // deduplicated from offering
    IReadOnlyList<string> SelectedColors,
    IReadOnlyList<DesignRowSummary> Rows,
    IReadOnlyList<DesignSlotSummary> SupportingImages)
{
    public IReadOnlyList<DesignPreviewColorOption> CatalogPreviewColors { get; init; } = [];
    public IReadOnlyList<BlueprintOffering> AvailableBlueprintOfferings { get; init; } = [];
    public IReadOnlyList<OfferingPlaceholder> AvailablePlaceholders { get; init; } = [];
    public string? SelectedProviderNetworkCode { get; init; }
    public string? SelectedBlueprintName { get; init; }
    public string? ProviderNetworkWarning { get; init; }
    public Guid? PersistedArtworkTargetId { get; init; }
    public bool HasPersistedArtworkTargetPreference { get; init; }
    public bool? PersistedTransparentBackground { get; init; }
    public bool IsDesignTriangleComplete { get; init; }
    public bool HasDefaultRowWithSelectedColor { get; init; }
    public bool HasStaleConfiguration { get; init; }
    public OfferingReadinessSummary? SelectedOfferingReadiness { get; init; }
    public bool CanRecoverStaleConfiguration { get; init; }
    public string? StaleConfigurationDisplayName { get; init; }
    public string RecoveryGuidance { get; init; } = string.Empty;
    public IReadOnlyList<FulfillmentOffering> RecoveryOfferings { get; init; } = [];
    public string? DefaultArtworkPrompt { get; init; }
    public string? ArtworkPromptOverride { get; init; }
    public string? ArtworkAdjustmentPrompt { get; init; }
    public ArtworkContrast ArtworkContrast { get; init; } = ArtworkContrast.DarkOnLight;
    public bool IncludeSllCompositionGuidance { get; init; }
    public IReadOnlyList<ArtworkStyle> AvailableArtworkStyles { get; init; } = [];
    public Guid? SelectedArtworkStyleId { get; init; }
    public int SelectedArtworkStyleReferenceCount { get; init; }
    public int MissingArtworkStyleReferenceCount { get; init; }
}
