using FusionCanvas.Domain.Workspace;
using FusionCanvas.Domain.Assets;
using FusionCanvas.Domain.Items;
using FusionCanvas.Domain.Products;
using FusionCanvas.Domain.Catalog;
using FusionCanvas.Domain.ContentRisk;
using FusionCanvas.Domain.Workflow;
using FusionCanvas.Domain.Concepts;
using FusionCanvas.Application.Workspaces;
using FusionCanvas.Application.AI;
using FusionCanvas.Application.Items;
using FusionCanvas.Application.Catalog;
using FusionCanvas.Application.Mockups;
using FusionCanvas.Application.ContentRisk;
using FusionCanvas.Application.Listings;
using FusionCanvas.Application.Stores;
using System.Text.Json;

namespace FusionCanvas.Application.DesignFiles;

public sealed class DesignStageService : IDesignStageService
{
    private readonly IWorkspaceRepository _repository;
    private readonly IWorkspaceFileStore _fileStore;
    private readonly IAiImageProvenanceCodec _provenanceCodec;
    private readonly Func<DateTimeOffset> _clock;
    private readonly Func<Guid> _newId;
    private readonly IMockupOutputInvalidationService? _mockupInvalidation;
    private readonly IContentRiskReviewService? _contentRiskReviews;
    private readonly IWorkspaceFileOutputStore? _outputStore;
    private readonly IArtworkImageProcessor? _artworkImageProcessor;

    public DesignStageService(
        IWorkspaceRepository repository,
        IWorkspaceFileStore fileStore,
        IAiImageProvenanceCodec provenanceCodec,
        Func<DateTimeOffset>? clock = null,
        Func<Guid>? newId = null,
        IContentRiskReviewService? contentRiskReviews = null,
        IMockupOutputInvalidationService? mockupInvalidation = null,
        IWorkspaceFileOutputStore? outputStore = null,
        IArtworkImageProcessor? artworkImageProcessor = null)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _fileStore = fileStore ?? throw new ArgumentNullException(nameof(fileStore));
        _provenanceCodec = provenanceCodec ?? throw new ArgumentNullException(nameof(provenanceCodec));
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _newId = newId ?? Guid.NewGuid;
        _mockupInvalidation = mockupInvalidation;
        _contentRiskReviews = contentRiskReviews;
        _outputStore = outputStore;
        _artworkImageProcessor = artworkImageProcessor;
    }

    public async Task<DesignStageState> LoadDesignStageStateAsync(Guid itemId, CancellationToken cancellationToken = default)
    {
        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        snapshot = await InitializeItemContrastFromStoreAsync(snapshot, itemId, cancellationToken).ConfigureAwait(false);
        return BuildState(snapshot, itemId);
    }

    private async Task<WorkspaceSnapshot> InitializeItemContrastFromStoreAsync(
        WorkspaceSnapshot snapshot,
        Guid itemId,
        CancellationToken cancellationToken)
    {
        var item = snapshot.Items.SingleOrDefault(value => value.Id == itemId);
        if (item is null) return snapshot;

        var metadata = ItemMetadataCodec.ParseMetadata(item.MetadataJson);
        if (Enum.TryParse<ArtworkContrast>(metadata.GetValueOrDefault(ItemMetadataCodec.ArtworkContrastKey), out var savedContrast)
            && Enum.IsDefined(savedContrast))
            return snapshot;

        var store = snapshot.Stores.SingleOrDefault(value => value.Id == item.StoreId);
        var contrast = StoreArtworkSettingsCodec.GetDefaultArtworkContrast(store?.MetadataJson);
        if (!ItemWorkflowPolicy.CanPerformOperation(item, ItemOperationKind.DesignStage).IsAllowed)
            return snapshot;

        metadata[ItemMetadataCodec.ArtworkContrastKey] = contrast.ToString();
        var updatedItem = item with
        {
            MetadataJson = ItemMetadataCodec.SerializeMetadata(metadata),
            UpdatedAt = _clock()
        };
        var updated = snapshot with
        {
            Items = [.. snapshot.Items.Where(value => value.Id != itemId), updatedItem]
        };
        await _repository.SaveAsync(updated, cancellationToken).ConfigureAwait(false);
        return updated;
    }

    public async Task<DesignStageResult> SelectConfigurationAsync(Guid itemId, Guid offeringId, CancellationToken cancellationToken = default)
    {
        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        var item = snapshot.Items.SingleOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return DesignStageResult.Failure("Item was not found.", BuildState(snapshot, itemId));
        }

        var editDecision = ItemWorkflowPolicy.CanPerformOperation(item, ItemOperationKind.DesignStage);
        if (!editDecision.IsAllowed)
        {
            return DesignStageResult.Failure(editDecision.Reason, BuildState(snapshot, itemId));
        }

        var normalizedOffering = snapshot.BlueprintOfferings.SingleOrDefault(offering => offering.Id == offeringId);
        var normalizedConfigurationIsValid = normalizedOffering is null
            || (normalizedOffering.StoreId == item.StoreId
                && !normalizedOffering.IsArchived
                && snapshot.Blueprints.Any(blueprint => blueprint.Id == normalizedOffering.BlueprintId && blueprint.StoreId == item.StoreId && !blueprint.IsArchived));
        var legacyConfigurationIsValid = normalizedOffering is not null || DesignStagePolicy.IsValidConfiguration(snapshot, itemId, offeringId);
        if (!normalizedConfigurationIsValid || !legacyConfigurationIsValid)
        {
            return DesignStageResult.Failure("The selected configuration is not valid for this item.", BuildState(snapshot, itemId));
        }

        var existingConfiguration = snapshot.ItemListingConfigurations.SingleOrDefault(value => value.ItemId == itemId);
        if (existingConfiguration is not null
            && existingConfiguration.OfferingId != offeringId
            && snapshot.ItemListingDetails.Any(value => value.ItemId == itemId))
        {
            try
            {
                var migration = new ManualListingDetailsService(_repository, _clock, _newId)
                    .PreviewMigration(snapshot, itemId, offeringId);
                return DesignStageResult.Failure("Review and confirm the fulfillment migration before changing this Offering.", BuildState(snapshot, itemId)) with
                { MigrationPreview = migration };
            }
            catch (InvalidOperationException exception)
            {
                return DesignStageResult.Failure(exception.Message, BuildState(snapshot, itemId));
            }
        }

        if (existingConfiguration is not null
            && existingConfiguration.OfferingId != offeringId
            && snapshot.DesignSlotAssignments.Any(value => snapshot.DesignVariantRows.Any(row => row.ItemId == itemId && row.Id == value.RowId) && value.AssetId is not null))
        {
            return DesignStageResult.Failure("Download and manually adapt the current artwork before changing the Offering. The current artwork has not been removed.", BuildState(snapshot, itemId));
        }

        var updated = ReplaceConfiguration(snapshot, item, offeringId);
        updated = EnsureDefaultArtworkVariant(updated, itemId, offeringId);
        if (existingConfiguration is null && snapshot.ItemListingDetails.SingleOrDefault(value => value.ItemId == itemId) is { } firstSetupDetails)
        {
            updated = updated with
            {
                ItemListingDetails = [.. updated.ItemListingDetails.Where(value => value.ItemId != itemId), firstSetupDetails with
                {
                    OfferingId = offeringId,
                    ShippingOptionName = null,
                    CustomerShippingCharge = null,
                    ExpectedSellerShippingCost = null,
                    DeliveryEstimate = null
                }]
            };
        }

        return await SaveDesignMutationAsync(updated, itemId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<DesignStageResult> ConfirmOfferingMigrationAsync(OfferingMigrationPreview preview, CancellationToken cancellationToken = default)
    {
        try
        {
            var current = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
            var item = current.Items.SingleOrDefault(value => value.Id == preview.ItemId)
                ?? throw new InvalidOperationException("Item was not found.");
            var editDecision = ItemWorkflowPolicy.CanPerformOperation(item, ItemOperationKind.DesignStage);
            if (!editDecision.IsAllowed) throw new InvalidOperationException(editDecision.Reason);
            await new ManualListingDetailsService(_repository, _clock, _newId)
                .ConfirmMigrationAsync(preview, cancellationToken).ConfigureAwait(false);
            var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
            return DesignStageResult.Success(BuildState(snapshot, preview.ItemId));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
            return DesignStageResult.Failure(exception.Message, BuildState(snapshot, preview.ItemId));
        }
    }

    public async Task<DesignStageResult> RecoverStaleConfigurationAsync(Guid itemId, Guid offeringId, CancellationToken cancellationToken = default)
    {
        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        var item = snapshot.Items.SingleOrDefault(value => value.Id == itemId);
        if (item is null)
        {
            return DesignStageResult.Failure("Item was not found.", BuildState(snapshot, itemId));
        }

        var editDecision = ItemWorkflowPolicy.CanPerformOperation(item, ItemOperationKind.DesignStage);
        if (!editDecision.IsAllowed)
        {
            return DesignStageResult.Failure(editDecision.Reason, BuildState(snapshot, itemId));
        }

        var store = snapshot.Stores.SingleOrDefault(value => value.Id == item.StoreId);
        if (store is null || store.IsArchived)
        {
            return DesignStageResult.Failure("The item's Store must be active before its listing configuration can be recovered.", BuildState(snapshot, itemId));
        }

        var currentConfiguration = snapshot.ItemListingConfigurations.SingleOrDefault(value => value.ItemId == itemId);
        if (currentConfiguration is null || !IsStaleConfiguration(snapshot, item, currentConfiguration.OfferingId))
        {
            return DesignStageResult.Failure("The item's listing configuration is no longer stale. Reload Design before trying again.", BuildState(snapshot, itemId));
        }

        if (!IsActiveNormalizedOfferingForStore(snapshot, item.StoreId, offeringId)
            || !HasSameStoreCompatibilityOffering(snapshot, item.StoreId, offeringId))
        {
            return DesignStageResult.Failure("The replacement listing configuration must be an active Offering from this item's Store.", BuildState(snapshot, itemId));
        }

        if (snapshot.DesignSlotAssignments.Any(value => snapshot.DesignVariantRows.Any(row => row.ItemId == itemId && row.Id == value.RowId) && value.AssetId is not null))
        {
            return DesignStageResult.Failure("Download and manually adapt the current artwork before changing the Offering. The current artwork has not been removed.", BuildState(snapshot, itemId));
        }

        var updated = EnsureDefaultArtworkVariant(ReplaceConfiguration(snapshot, item, offeringId), itemId, offeringId);
        return await SaveDesignMutationAsync(updated, itemId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<DesignStageResult> AddArtworkVariantAsync(Guid itemId, ArtworkContrastIntent? contrastIntent = null, CancellationToken cancellationToken = default)
    {
        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        var item = snapshot.Items.SingleOrDefault(value => value.Id == itemId);
        if (item is null) return DesignStageResult.Failure("Item was not found.");

        var editDecision = ItemWorkflowPolicy.CanPerformOperation(item, ItemOperationKind.DesignStage);
        if (!editDecision.IsAllowed) return DesignStageResult.Failure(editDecision.Reason, BuildState(snapshot, itemId));

        var offeringId = snapshot.ItemListingConfigurations.SingleOrDefault(value => value.ItemId == itemId)?.OfferingId;
        if (offeringId is null || IsStaleConfiguration(snapshot, item, offeringId.Value))
            return DesignStageResult.Failure("Select an active Offering before adding artwork variants.", BuildState(snapshot, itemId));

        var hadDefaultVariant = snapshot.DesignVariantRows.Any(value => value.ItemId == itemId && value.IsDefault);
        var updated = EnsureDefaultArtworkVariant(snapshot, itemId, offeringId.Value);
        if (!hadDefaultVariant)
            return await SaveDesignMutationAsync(updated, itemId, cancellationToken).ConfigureAwait(false);

        var nextOrder = updated.DesignVariantRows.Where(value => value.ItemId == itemId).Select(value => value.SortOrder).DefaultIfEmpty(-1).Max() + 1;
        var variant = new DesignVariantRow(_newId(), itemId, false, nextOrder, contrastIntent);
        var areaIds = PlaceholderIdsForOffering(updated, offeringId.Value);
        updated = updated with
        {
            DesignVariantRows = [.. updated.DesignVariantRows, variant],
            DesignSlotAssignments = [.. updated.DesignSlotAssignments, .. areaIds.Select(areaId => new DesignSlotAssignment(variant.Id, areaId, null))]
        };
        DesignStagePolicy.ValidateArtworkVariants(itemId, updated.DesignVariantRows, updated.DesignSlotAssignments);
        return await SaveDesignMutationAsync(updated, itemId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<DesignStageResult> SaveArtworkPreferencesAsync(Guid itemId, Guid? designAreaId, bool transparentBackground, CancellationToken cancellationToken = default)
    {
        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        var item = snapshot.Items.SingleOrDefault(value => value.Id == itemId);
        if (item is null)
        {
            return DesignStageResult.Failure("Item was not found.");
        }

        var editDecision = ItemWorkflowPolicy.CanPerformOperation(item, ItemOperationKind.DesignStage);
        if (!editDecision.IsAllowed)
        {
            return DesignStageResult.Failure(editDecision.Reason, BuildState(snapshot, itemId));
        }

        var offeringId = snapshot.ItemListingConfigurations.SingleOrDefault(value => value.ItemId == itemId)?.OfferingId;
        if (designAreaId is not null && (offeringId is null || !PlaceholderIdsForOffering(snapshot, offeringId.Value).Contains(designAreaId.Value)))
        {
            return DesignStageResult.Failure("The selected Design Area is not active for this Listing Configuration.", BuildState(snapshot, itemId));
        }

        var metadata = ItemMetadataCodec.ParseMetadata(item.MetadataJson);
        metadata[ItemMetadataCodec.ArtworkTargetPreferenceKey] = "true";
        metadata[ItemMetadataCodec.ArtworkTargetIdKey] = designAreaId?.ToString() ?? string.Empty;
        metadata[ItemMetadataCodec.ArtworkTransparentBackgroundKey] = transparentBackground.ToString();

        var updatedItem = item with
        {
            MetadataJson = ItemMetadataCodec.SerializeMetadata(metadata),
            UpdatedAt = _clock()
        };
        var updated = snapshot with
        {
            Items = [.. snapshot.Items.Where(value => value.Id != itemId), updatedItem]
        };
        return await SaveDesignMutationAsync(updated, itemId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<DesignStageResult> SaveArtworkPromptPreferencesAsync(
        Guid itemId,
        string? promptOverride,
        string? adjustmentPrompt,
        ArtworkContrast contrast,
        bool includeSllCompositionGuidance,
        CancellationToken cancellationToken = default)
    {
        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        var item = snapshot.Items.SingleOrDefault(value => value.Id == itemId);
        if (item is null)
        {
            return DesignStageResult.Failure("Item was not found.");
        }

        var editDecision = ItemWorkflowPolicy.CanPerformOperation(item, ItemOperationKind.DesignStage);
        if (!editDecision.IsAllowed)
        {
            return DesignStageResult.Failure(editDecision.Reason, BuildState(snapshot, itemId));
        }

        var metadata = ItemMetadataCodec.ParseMetadata(item.MetadataJson);
        metadata[ItemMetadataCodec.ArtworkContrastKey] = contrast.ToString();
        metadata[ItemMetadataCodec.ArtworkIncludeSllCompositionGuidanceKey] = includeSllCompositionGuidance.ToString();
        if (string.IsNullOrWhiteSpace(promptOverride))
        {
            metadata.Remove(ItemMetadataCodec.ArtworkPromptOverrideKey);
        }
        else
        {
            metadata[ItemMetadataCodec.ArtworkPromptOverrideKey] = promptOverride;
        }
        if (string.IsNullOrWhiteSpace(adjustmentPrompt))
        {
            metadata.Remove(ItemMetadataCodec.ArtworkAdjustmentPromptKey);
        }
        else
        {
            metadata[ItemMetadataCodec.ArtworkAdjustmentPromptKey] = adjustmentPrompt;
        }

        var updatedItem = item with
        {
            MetadataJson = ItemMetadataCodec.SerializeMetadata(metadata),
            UpdatedAt = _clock()
        };
        var updated = snapshot with
        {
            Items = [.. snapshot.Items.Where(value => value.Id != itemId), updatedItem]
        };
        return await SaveDesignMutationAsync(updated, itemId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<DesignStageResult> SaveArtworkStyleSelectionAsync(Guid itemId, Guid? styleId, CancellationToken cancellationToken = default)
    {
        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        var item = snapshot.Items.SingleOrDefault(value => value.Id == itemId);
        if (item is null) return DesignStageResult.Failure("Item was not found.");
        var decision = ItemWorkflowPolicy.CanPerformOperation(item, ItemOperationKind.DesignStage);
        if (!decision.IsAllowed) return DesignStageResult.Failure(decision.Reason, BuildState(snapshot, itemId));
        var workspaceId = snapshot.Stores.SingleOrDefault(value => value.Id == item.StoreId)?.WorkspaceId;
        if (styleId is Guid selectedId && !snapshot.ArtworkStyles.Any(value => value.Id == selectedId && value.WorkspaceId == workspaceId))
            return DesignStageResult.Failure("The selected artwork style is not available in this workspace.", BuildState(snapshot, itemId));

        var metadata = ItemMetadataCodec.ParseMetadata(item.MetadataJson);
        if (styleId is Guid id) metadata[ItemMetadataCodec.ArtworkStyleIdKey] = id.ToString();
        else metadata.Remove(ItemMetadataCodec.ArtworkStyleIdKey);
        var updatedItem = item with { MetadataJson = ItemMetadataCodec.SerializeMetadata(metadata), UpdatedAt = _clock() };
        var updated = snapshot with { Items = [.. snapshot.Items.Where(value => value.Id != itemId), updatedItem] };
        return await SaveDesignMutationAsync(updated, itemId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<DesignStageResult> AddSelectedColorAsync(Guid itemId, string colorValue, CancellationToken cancellationToken = default)
    {
        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        var item = snapshot.Items.SingleOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return DesignStageResult.Failure("Item was not found.");
        }

        var editDecision = ItemWorkflowPolicy.CanPerformOperation(item, ItemOperationKind.DesignStage);
        if (!editDecision.IsAllowed)
        {
            return DesignStageResult.Failure(editDecision.Reason, BuildState(snapshot, itemId));
        }

        var cleaned = colorValue?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return DesignStageResult.Failure("Color value is required.", BuildState(snapshot, itemId));
        }

        // Check if already selected
        if (snapshot.DesignSelectedColors.Any(c => c.ItemId == itemId &&
            string.Equals(c.ColorValue, cleaned, StringComparison.OrdinalIgnoreCase)))
        {
            return DesignStageResult.Success(BuildState(snapshot, itemId)); // Idempotent
        }

        // Add to selected colors
        var newColor = new DesignSelectedColor(itemId, cleaned);
        var updatedSelected = new List<DesignSelectedColor>(snapshot.DesignSelectedColors) { newColor };

        // Ensure there is a default row with this color
        var defaultRow = snapshot.DesignVariantRows.SingleOrDefault(r => r.ItemId == itemId && r.IsDefault);
        List<DesignVariantRow> updatedRows;
        List<DesignVariantRowColor> updatedRowColors;
        IReadOnlyList<DesignSlotAssignment> updatedAssignments = snapshot.DesignSlotAssignments;

        // Get area IDs for slot creation (if config is available)
        var config = snapshot.ItemListingConfigurations.SingleOrDefault(c => c.ItemId == itemId);
        var areaIds = config is not null
            ? PlaceholderIdsForOffering(snapshot, config.OfferingId)
            : [];

        if (defaultRow is null)
        {
            // Create default row with empty slot assignments for each design area
            var rowId = _newId();
            defaultRow = new DesignVariantRow(rowId, itemId, true, 0);
            updatedRows = [.. snapshot.DesignVariantRows, defaultRow];
            updatedRowColors = [.. snapshot.DesignVariantRowColors, new DesignVariantRowColor(rowId, cleaned)];

            if (areaIds.Count > 0)
            {
                var newAssignments = areaIds
                    .Select(areaId => new DesignSlotAssignment(rowId, areaId, null))
                    .ToArray();
                updatedAssignments = [.. snapshot.DesignSlotAssignments, .. newAssignments];
            }
        }
        else
        {
            updatedRows = [.. snapshot.DesignVariantRows];
            updatedRowColors = [.. snapshot.DesignVariantRowColors, new DesignVariantRowColor(defaultRow.Id, cleaned)];

            // If the default row exists but has no slot assignments (e.g., from before this fix), create them
            var existingDefaultAssignments = snapshot.DesignSlotAssignments
                .Where(a => a.RowId == defaultRow.Id)
                .Select(a => a.DesignAreaId)
                .ToHashSet();
            var missingAreaIds = areaIds.Where(id => !existingDefaultAssignments.Contains(id)).ToArray();
            if (missingAreaIds.Length > 0)
            {
                var newAssignments = missingAreaIds
                    .Select(areaId => new DesignSlotAssignment(defaultRow.Id, areaId, null))
                    .ToArray();
                updatedAssignments = [.. snapshot.DesignSlotAssignments, .. newAssignments];
            }
        }

        var updated = snapshot with
        {
            DesignSelectedColors = updatedSelected,
            DesignVariantRows = updatedRows,
            DesignVariantRowColors = updatedRowColors,
            DesignSlotAssignments = updatedAssignments
        };

        // Validate partition
        DesignStagePolicy.ValidatePartition(itemId, updated.DesignSelectedColors, updated.DesignVariantRows, updated.DesignVariantRowColors);

        return await SaveDesignMutationAsync(updated, itemId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<DesignStageResult> RemoveSelectedColorAsync(Guid itemId, string colorValue, CancellationToken cancellationToken = default)
    {
        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        var item = snapshot.Items.SingleOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return DesignStageResult.Failure("Item was not found.");
        }

        var editDecision = ItemWorkflowPolicy.CanPerformOperation(item, ItemOperationKind.DesignStage);
        if (!editDecision.IsAllowed)
        {
            return DesignStageResult.Failure(editDecision.Reason, BuildState(snapshot, itemId));
        }

        var cleaned = colorValue?.Trim() ?? string.Empty;
        var updatedSelected = snapshot.DesignSelectedColors
            .Where(c => !(c.ItemId == itemId && string.Equals(c.ColorValue, cleaned, StringComparison.OrdinalIgnoreCase)))
            .ToArray();

        // Remove from row colors
        var rowsForItem = snapshot.DesignVariantRows.Where(r => r.ItemId == itemId).Select(r => r.Id).ToHashSet();
        var updatedRowColors = snapshot.DesignVariantRowColors
            .Where(c => !(rowsForItem.Contains(c.RowId) &&
                string.Equals(c.ColorValue, cleaned, StringComparison.OrdinalIgnoreCase)))
            .ToArray();

        var updated = snapshot with
        {
            DesignSelectedColors = updatedSelected,
            DesignVariantRowColors = updatedRowColors
        };

        // Validate partition (should pass since we removed the color cleanly)
        if (updatedSelected.Any(c => c.ItemId == itemId))
        {
            DesignStagePolicy.ValidatePartition(itemId, updated.DesignSelectedColors, updated.DesignVariantRows, updated.DesignVariantRowColors);
        }

        return await SaveDesignMutationAsync(updated, itemId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<DesignStageResult> MakeSpecificForColorAsync(Guid itemId, string colorValue, CancellationToken cancellationToken = default)
    {
        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        var item = snapshot.Items.SingleOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return DesignStageResult.Failure("Item was not found.");
        }

        var editDecision = ItemWorkflowPolicy.CanPerformOperation(item, ItemOperationKind.DesignStage);
        if (!editDecision.IsAllowed)
        {
            return DesignStageResult.Failure(editDecision.Reason, BuildState(snapshot, itemId));
        }

        var cleaned = colorValue?.Trim() ?? string.Empty;
        var config = snapshot.ItemListingConfigurations.SingleOrDefault(c => c.ItemId == itemId);
        if (config is null)
        {
            return DesignStageResult.Failure("Item has no listing configuration.", BuildState(snapshot, itemId));
        }

        // Find the current row that serves this color
        var currentRowColor = snapshot.DesignVariantRowColors
            .FirstOrDefault(c => string.Equals(c.ColorValue, cleaned, StringComparison.OrdinalIgnoreCase) &&
                snapshot.DesignVariantRows.Any(r => r.Id == c.RowId && r.ItemId == itemId));

        if (currentRowColor is null)
        {
            return DesignStageResult.Failure($"Color '{cleaned}' is not in any row.", BuildState(snapshot, itemId));
        }

        // Create new specific row
        var newRowId = _newId();
        var maxSort = snapshot.DesignVariantRows
            .Where(r => r.ItemId == itemId)
            .Select(r => r.SortOrder)
            .DefaultIfEmpty(-1)
            .Max();
        var newRow = new DesignVariantRow(newRowId, itemId, false, maxSort + 1);

        // Move color from old row to new row
        var updatedRowColors = snapshot.DesignVariantRowColors
            .Where(c => !(c.RowId == currentRowColor.RowId &&
                string.Equals(c.ColorValue, cleaned, StringComparison.OrdinalIgnoreCase)))
            .Concat([new DesignVariantRowColor(newRowId, cleaned)])
            .ToArray();

        // Create empty slots for the new row for each design area
        var areaIds = PlaceholderIdsForOffering(snapshot, config.OfferingId);
        var newAssignments = areaIds
            .Select(areaId => new DesignSlotAssignment(newRowId, areaId, null))
            .ToArray();

        var updatedRows = new List<DesignVariantRow>([.. snapshot.DesignVariantRows, newRow]);
        var updated = snapshot with
        {
            DesignVariantRows = updatedRows,
            DesignVariantRowColors = updatedRowColors,
            DesignSlotAssignments = [.. snapshot.DesignSlotAssignments, .. newAssignments]
        };

        // Check if old row is now empty — if so remove it along with its slot assignments
        var oldRowRemaining = updatedRowColors.Count(c => c.RowId == currentRowColor.RowId);
        if (oldRowRemaining == 0 && !snapshot.DesignVariantRows.Single(r => r.Id == currentRowColor.RowId).IsDefault)
        {
            updated = updated with
            {
                DesignVariantRows = [.. updated.DesignVariantRows.Where(r => r.Id != currentRowColor.RowId)],
                DesignVariantRowColors = [.. updated.DesignVariantRowColors.Where(c => c.RowId != currentRowColor.RowId)],
                DesignSlotAssignments = [.. updated.DesignSlotAssignments.Where(a => a.RowId != currentRowColor.RowId)]
            };
        }

        DesignStagePolicy.ValidatePartition(itemId, updated.DesignSelectedColors, updated.DesignVariantRows, updated.DesignVariantRowColors);

        return await SaveDesignMutationAsync(updated, itemId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<DesignStageResult> RemoveSpecificRowAsync(Guid itemId, Guid rowId, CancellationToken cancellationToken = default)
    {
        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        var item = snapshot.Items.SingleOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return DesignStageResult.Failure("Item was not found.");
        }

        var editDecision = ItemWorkflowPolicy.CanPerformOperation(item, ItemOperationKind.DesignStage);
        if (!editDecision.IsAllowed)
        {
            return DesignStageResult.Failure(editDecision.Reason, BuildState(snapshot, itemId));
        }

        var row = snapshot.DesignVariantRows.SingleOrDefault(r => r.Id == rowId && r.ItemId == itemId);
        if (row is null)
        {
            return DesignStageResult.Failure("Row was not found.", BuildState(snapshot, itemId));
        }

        if (row.IsDefault)
        {
            return DesignStageResult.Failure("Cannot remove the default row.", BuildState(snapshot, itemId));
        }

        // Find the default row
        var defaultRow = snapshot.DesignVariantRows.Single(r => r.ItemId == itemId && r.IsDefault);

        // Move all colors from this row to the default row
        var movingColors = snapshot.DesignVariantRowColors
            .Where(c => c.RowId == rowId)
            .ToArray();

        var updatedRowColors = snapshot.DesignVariantRowColors
            .Where(c => c.RowId != rowId)
            .Concat(movingColors.Select(c => new DesignVariantRowColor(defaultRow.Id, c.ColorValue)))
            .ToArray();

        // Remove the specific row and its slot assignments
        var updated = snapshot with
        {
            DesignVariantRows = [.. snapshot.DesignVariantRows.Where(r => r.Id != rowId)],
            DesignVariantRowColors = updatedRowColors,
            ListingColorSelections = [.. snapshot.ListingColorSelections.Select(selection =>
                selection.ItemId == itemId && selection.ArtworkVariantId == rowId
                    ? selection with { ArtworkVariantId = defaultRow.Id }
                    : selection)],
            DesignSlotAssignments = [.. snapshot.DesignSlotAssignments.Where(a => a.RowId != rowId)]
        };

        DesignStagePolicy.ValidatePartition(itemId, updated.DesignSelectedColors, updated.DesignVariantRows, updated.DesignVariantRowColors);

        await _repository.SaveAsync(updated, cancellationToken).ConfigureAwait(false);
        return DesignStageResult.Success(BuildState(updated, itemId));
    }

    public async Task<DesignStageResult> AssignSlotImageAsync(Guid itemId, Guid rowId, Guid designAreaId, string sourcePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            return DesignStageResult.Failure("A source file path is required.");
        }

        if (!IsPng(sourcePath))
        {
            return DesignStageResult.Failure("Only PNG files can be assigned to final design artwork slots. The selected file was not imported.");
        }

        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        var item = snapshot.Items.SingleOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return DesignStageResult.Failure("Item was not found.");
        }

        var editDecision = ItemWorkflowPolicy.CanPerformOperation(item, ItemOperationKind.DesignStage);
        if (!editDecision.IsAllowed)
        {
            return DesignStageResult.Failure(editDecision.Reason, BuildState(snapshot, itemId));
        }

        // Check slot exists
        var existing = snapshot.DesignSlotAssignments.SingleOrDefault(a => a.RowId == rowId && a.DesignAreaId == designAreaId);
        if (existing is null)
        {
            return DesignStageResult.Failure("Slot assignment not found for this row and design area.", BuildState(snapshot, itemId));
        }

        return await ImportAndAssignSlotAsync(snapshot, item, rowId, designAreaId, sourcePath, existing.AssetId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<DesignStageResult> ReplaceSlotImageAsync(Guid itemId, Guid rowId, Guid designAreaId, string sourcePath, CancellationToken cancellationToken = default)
    {
        // Same logic as assign - just replaces
        return await AssignSlotImageAsync(itemId, rowId, designAreaId, sourcePath, cancellationToken).ConfigureAwait(false);
    }

    public async Task<DesignStageResult> RemoveSlotImageAsync(Guid itemId, Guid rowId, Guid designAreaId, CancellationToken cancellationToken = default)
    {
        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        var item = snapshot.Items.SingleOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return DesignStageResult.Failure("Item was not found.");
        }

        var editDecision = ItemWorkflowPolicy.CanPerformOperation(item, ItemOperationKind.DesignStage);
        if (!editDecision.IsAllowed)
        {
            return DesignStageResult.Failure(editDecision.Reason, BuildState(snapshot, itemId));
        }

        var assignment = snapshot.DesignSlotAssignments.SingleOrDefault(a => a.RowId == rowId && a.DesignAreaId == designAreaId);
        if (assignment is null)
        {
            return DesignStageResult.Failure("Slot assignment not found.", BuildState(snapshot, itemId));
        }

        var assetId = assignment.AssetId;

        // Remove slot binding + asset + link in one save
        var updated = snapshot with
        {
            DesignSlotAssignments = [.. snapshot.DesignSlotAssignments
                .Where(a => !(a.RowId == rowId && a.DesignAreaId == designAreaId)),
                new DesignSlotAssignment(rowId, designAreaId, null)],
            Assets = assetId is not null
                ? [.. snapshot.Assets.Where(a => a.Id != assetId)]
                : snapshot.Assets,
            AssetLinks = assetId is not null
                ? [.. snapshot.AssetLinks.Where(l => l.AssetId != assetId)]
                : snapshot.AssetLinks
        };

        try
        {
            await _repository.SaveAsync(updated, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return DesignStageResult.Failure($"Slot image removal could not be persisted. {exception.Message}", BuildState(snapshot, itemId));
        }

        // Best-effort file cleanup after successful save
        if (assetId is not null)
        {
            var oldAsset = snapshot.Assets.SingleOrDefault(a => a.Id == assetId);
            if (oldAsset is not null)
            {
                _fileStore.TryDelete(oldAsset.WorkspaceRelativePath);
            }

            await InvalidateMockupsAsync(itemId, new HashSet<Guid> { assetId.Value }, false, cancellationToken).ConfigureAwait(false);
        }

        return DesignStageResult.Success(BuildState(updated, itemId));
    }

    public async Task<Stream> OpenSlotPreviewAsync(Guid rowId, Guid designAreaId, CancellationToken cancellationToken = default)
    {
        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        var assignment = snapshot.DesignSlotAssignments.SingleOrDefault(a => a.RowId == rowId && a.DesignAreaId == designAreaId)
            ?? throw new InvalidOperationException("Slot assignment not found.");

        if (assignment.AssetId is null)
        {
            throw new InvalidOperationException("Slot has no image assigned.");
        }

        var asset = snapshot.Assets.SingleOrDefault(a => a.Id == assignment.AssetId)
            ?? throw new InvalidOperationException("Slot asset not found.");

        return await _fileStore.OpenReadAsync(asset.WorkspaceRelativePath, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ArtworkInspectionResult> InspectSlotArtworkAsync(
        Guid itemId,
        Guid rowId,
        Guid designAreaId,
        CancellationToken cancellationToken = default)
    {
        if (_artworkImageProcessor is null)
            return ArtworkInspectionResult.Failure("Artwork adjustment is unavailable.");

        var resolved = await ResolveArtworkSlotAsync(itemId, rowId, designAreaId, requireEditable: false, cancellationToken).ConfigureAwait(false);
        if (!resolved.Succeeded)
            return ArtworkInspectionResult.Failure(resolved.Error!);

        try
        {
            var bytes = await ReadAssetBytesAsync(resolved.Asset!, cancellationToken).ConfigureAwait(false);
            await using var stream = new MemoryStream(bytes, writable: false);
            var inspection = await _artworkImageProcessor.InspectAsync(stream, cancellationToken).ConfigureAwait(false);
            return ArtworkInspectionResult.Success(resolved.Asset!.Id, resolved.Asset.Name, bytes, inspection);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return ArtworkInspectionResult.Failure($"The managed artwork could not be inspected. {exception.Message}");
        }
    }

    public async Task<DesignStageResult> ApplySlotArtworkAdjustmentAsync(
        Guid itemId,
        Guid rowId,
        Guid designAreaId,
        ArtworkPixelRectangle targetBounds,
        CancellationToken cancellationToken = default)
    {
        if (_outputStore is null || _artworkImageProcessor is null)
            return DesignStageResult.Failure("Artwork adjustment is unavailable.");
        if (!targetBounds.IsFinitePositive)
            return DesignStageResult.Failure("The artwork adjustment bounds are invalid.");

        var resolved = await ResolveArtworkSlotAsync(itemId, rowId, designAreaId, requireEditable: true, cancellationToken).ConfigureAwait(false);
        if (!resolved.Succeeded)
            return DesignStageResult.Failure(resolved.Error!, resolved.Snapshot is null ? null : BuildState(resolved.Snapshot, itemId));

        var snapshot = resolved.Snapshot!;
        var sourceAsset = resolved.Asset!;
        byte[] sourceBytes;
        byte[] transformedBytes;
        try
        {
            sourceBytes = await ReadAssetBytesAsync(sourceAsset, cancellationToken).ConfigureAwait(false);
            await using var sourceStream = new MemoryStream(sourceBytes, writable: false);
            var inspection = await _artworkImageProcessor.InspectAsync(sourceStream, cancellationToken).ConfigureAwait(false);
            if (inspection.VisibleBounds is not ArtworkPixelRectangle visibleBounds)
                return DesignStageResult.Failure("No visible artwork was found in this image.", BuildState(snapshot, itemId));

            await using var transformStream = new MemoryStream(sourceBytes, writable: false);
            transformedBytes = await _artworkImageProcessor.TransformAsync(
                transformStream,
                visibleBounds,
                targetBounds,
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return DesignStageResult.Failure($"The adjusted artwork could not be rendered. {exception.Message}", BuildState(snapshot, itemId));
        }

        cancellationToken.ThrowIfCancellationRequested();
        ManagedWorkspaceFile? backupOutput = null;
        ManagedWorkspaceFile? artworkOutput = null;
        try
        {
            var backupName = BuildBeforeAdjustmentName(sourceAsset.Name, _clock());
            await using (var backupStream = new MemoryStream(sourceBytes, writable: false))
                backupOutput = await _outputStore.SaveAsync(backupName, AssetKind.ReferenceImage, backupStream, cancellationToken).ConfigureAwait(false);
            await using (var artworkStream = new MemoryStream(transformedBytes, writable: false))
                artworkOutput = await _outputStore.SaveAsync(sourceAsset.Name, AssetKind.ExportedImage, artworkStream, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await CleanupStagedArtworkFilesAsync(backupOutput, artworkOutput).ConfigureAwait(false);
            return DesignStageResult.Failure($"The adjusted artwork could not be written to managed storage. {exception.Message}", BuildState(snapshot, itemId));
        }
        catch (OperationCanceledException)
        {
            await CleanupStagedArtworkFilesAsync(backupOutput, artworkOutput).ConfigureAwait(false);
            throw;
        }

        var now = _clock();
        var backupId = _newId();
        var replacementId = _newId();
        var backupAsset = new Asset(
            backupId,
            resolved.Item!.StoreId,
            backupOutput!.Name,
            $"Before artwork adjustment: {sourceAsset.Name}",
            AssetKind.ReferenceImage,
            backupOutput.WorkspaceRelativePath,
            sourceAsset.OriginalSourcePath,
            isMissing: false,
            isArchived: false,
            now,
            now,
            JsonSerializer.Serialize(new { sourceAssetId = sourceAsset.Id, operation = "artwork-adjustment-before-image" }));
        var replacementAsset = new Asset(
            replacementId,
            resolved.Item.StoreId,
            sourceAsset.Name,
            sourceAsset.Description,
            AssetKind.ExportedImage,
            artworkOutput!.WorkspaceRelativePath,
            sourceAsset.OriginalSourcePath,
            isMissing: false,
            isArchived: false,
            now,
            now,
            sourceAsset.MetadataJson);
        var backupLink = new AssetLink(backupId, WorkspaceEntityKind.Item, itemId);
        var replacementLink = new AssetLink(replacementId, WorkspaceEntityKind.Item, itemId);
        var reviewTarget = new ContentRiskReviewTarget(replacementId, ContentRiskOwnerKind.Asset, ContentRiskContentKind.Image, "design.asset");
        var review = ContentRiskReview.Unreviewed(reviewTarget, ContentRiskFingerprint.ForImage(reviewTarget, transformedBytes));
        var isGenerated = _provenanceCodec.TryDeserialize(sourceAsset.MetadataJson, out _);
        var usedElsewhere = snapshot.DesignSlotAssignments.Any(assignment =>
            assignment.AssetId == sourceAsset.Id
            && (assignment.RowId != rowId || assignment.DesignAreaId != designAreaId));
        var preserveSourceAsset = isGenerated || usedElsewhere;
        var updated = snapshot with
        {
            Assets = [.. snapshot.Assets.Where(asset => preserveSourceAsset || asset.Id != sourceAsset.Id), backupAsset, replacementAsset],
            AssetLinks = [.. snapshot.AssetLinks.Where(link => preserveSourceAsset || link.AssetId != sourceAsset.Id), backupLink, replacementLink],
            DesignSlotAssignments = [.. snapshot.DesignSlotAssignments.Select(assignment =>
                assignment.RowId == rowId && assignment.DesignAreaId == designAreaId
                    ? assignment with { AssetId = replacementId }
                    : assignment)],
            ContentRiskReviews = [.. snapshot.ContentRiskReviews.Where(existing =>
                existing.Target.OwnerId != sourceAsset.Id && existing.Target.OwnerId != replacementId), review]
        };

        try
        {
            await _repository.SaveAsync(updated, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await CleanupStagedArtworkFilesAsync(backupOutput, artworkOutput).ConfigureAwait(false);
            return DesignStageResult.Failure($"The adjusted artwork could not be saved. {exception.Message}", BuildState(snapshot, itemId));
        }
        catch (OperationCanceledException)
        {
            await CleanupStagedArtworkFilesAsync(backupOutput, artworkOutput).ConfigureAwait(false);
            throw;
        }

        if (!preserveSourceAsset)
            _fileStore.TryDelete(sourceAsset.WorkspaceRelativePath);

        await InvalidateMockupsAsync(itemId, new HashSet<Guid> { sourceAsset.Id }, false, cancellationToken).ConfigureAwait(false);
        if (_contentRiskReviews is not null)
        {
            try
            {
                await _contentRiskReviews.ReviewImageAsync(reviewTarget, "image/png", transformedBytes, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // The persisted Unreviewed state remains visible when advisory review cannot run.
            }
        }

        return DesignStageResult.Success(BuildState(updated, itemId));
    }

    public async Task ExportSlotImageAsync(Guid rowId, Guid designAreaId, string destinationPath, CancellationToken cancellationToken = default)
    {
        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        var assignment = snapshot.DesignSlotAssignments.SingleOrDefault(a => a.RowId == rowId && a.DesignAreaId == designAreaId)
            ?? throw new InvalidOperationException("Slot assignment not found.");

        if (assignment.AssetId is null)
        {
            throw new InvalidOperationException("Slot has no image assigned.");
        }

        var asset = snapshot.Assets.SingleOrDefault(a => a.Id == assignment.AssetId)
            ?? throw new InvalidOperationException("Slot asset not found.");

        await _fileStore.ExportCopyAsync(asset.WorkspaceRelativePath, destinationPath, cancellationToken).ConfigureAwait(false);
    }

    public async Task ExportSupportingImageAsync(Guid assetId, string destinationPath, CancellationToken cancellationToken = default)
    {
        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        var asset = snapshot.Assets.SingleOrDefault(a => a.Id == assetId)
            ?? throw new InvalidOperationException("Supporting image asset not found.");

        await _fileStore.ExportCopyAsync(asset.WorkspaceRelativePath, destinationPath, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DesignSlotSummary>> ListSupportingImagesAsync(Guid itemId, CancellationToken cancellationToken = default)
    {
        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        return ListSupportingImages(snapshot, itemId);
    }

    public async Task<DesignStageResult> ImportSupportingImageAsync(Guid itemId, string sourcePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            return DesignStageResult.Failure("A source file path is required.");
        }

        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        var item = snapshot.Items.SingleOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return DesignStageResult.Failure("Item was not found.");
        }

        var editDecision = ItemWorkflowPolicy.CanPerformOperation(item, ItemOperationKind.DesignStage);
        if (!editDecision.IsAllowed)
        {
            return DesignStageResult.Failure(editDecision.Reason, BuildState(snapshot, itemId));
        }

        ManagedWorkspaceFile imported;
        try
        {
            imported = await _fileStore.ImportAsync(sourcePath, AssetKind.ReferenceImage, cancellationToken).ConfigureAwait(false);
        }
        catch (FileNotFoundException)
        {
            return DesignStageResult.Failure("The selected source file was not found.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return DesignStageResult.Failure($"The supporting image could not be imported. {exception.Message}");
        }

        var assetId = _newId();
        var now = _clock();
        var asset = new Asset(
            assetId,
            item.StoreId,
            Path.GetFileName(sourcePath),
            null,
            AssetKind.ReferenceImage,
            imported.WorkspaceRelativePath,
            imported.OriginalSourcePath,
            isMissing: false,
            isArchived: false,
            now,
            now,
            "{}");
        var link = new AssetLink(assetId, WorkspaceEntityKind.Item, itemId);

        var updated = snapshot with
        {
            Assets = [.. snapshot.Assets, asset],
            AssetLinks = [.. snapshot.AssetLinks, link]
        };

        try
        {
            await _repository.SaveAsync(updated, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            var cleanup = await ManagedWorkspaceFileCleanup.TryDeleteAsync(_fileStore, imported.WorkspaceRelativePath).ConfigureAwait(false);
            ManagedWorkspaceFileCleanup.PreserveDiagnostic(exception, cleanup, "Supporting image import");
            if (exception is OperationCanceledException)
            {
                throw;
            }

            return DesignStageResult.Failure(
                $"The supporting image record could not be persisted. {exception.Message}{ManagedWorkspaceFileCleanup.FailureMessage(cleanup)}");
        }

        return DesignStageResult.Success(BuildState(updated, itemId));
    }

    public async Task<DesignStageResult> RemoveSupportingImageAsync(Guid itemId, Guid assetId, CancellationToken cancellationToken = default)
    {
        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        var item = snapshot.Items.SingleOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return DesignStageResult.Failure("Item was not found.");
        }

        var editDecision = ItemWorkflowPolicy.CanPerformOperation(item, ItemOperationKind.DesignStage);
        if (!editDecision.IsAllowed)
        {
            return DesignStageResult.Failure(editDecision.Reason, BuildState(snapshot, itemId));
        }

        var asset = snapshot.Assets.SingleOrDefault(a => a.Id == assetId);
        if (asset is null)
        {
            return DesignStageResult.Failure("Supporting image not found.");
        }

        if (snapshot.DesignSlotAssignments.Any(assignment => assignment.AssetId == assetId))
        {
            return DesignStageResult.Failure("Remove the artwork from its slot before permanently deleting the generated asset.", BuildState(snapshot, itemId));
        }

        var updated = snapshot with
        {
            Assets = [.. snapshot.Assets.Where(a => a.Id != assetId)],
            AssetLinks = [.. snapshot.AssetLinks.Where(l => l.AssetId != assetId)]
        };

        try
        {
            await _repository.SaveAsync(updated, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return DesignStageResult.Failure($"The supporting image removal could not be persisted. {exception.Message}");
        }

        _fileStore.TryDelete(asset.WorkspaceRelativePath);
        return DesignStageResult.Success(BuildState(updated, itemId));
    }

    // --- Private helpers ---

    private async Task<DesignStageResult> ImportAndAssignSlotAsync(
        WorkspaceSnapshot snapshot,
        Item item,
        Guid rowId,
        Guid designAreaId,
        string sourcePath,
        Guid? oldAssetId,
        CancellationToken cancellationToken)
    {
        ManagedWorkspaceFile imported;
        try
        {
            imported = await _fileStore.ImportAsync(sourcePath, AssetKind.ExportedImage, cancellationToken).ConfigureAwait(false);
        }
        catch (FileNotFoundException)
        {
            return DesignStageResult.Failure("The selected source file was not found.", BuildState(snapshot, item.Id));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return DesignStageResult.Failure($"The slot image could not be imported. {exception.Message}", BuildState(snapshot, item.Id));
        }

        byte[] managedBytes;
        try
        {
            await using var importedStream = await _fileStore.OpenReadAsync(imported.WorkspaceRelativePath, cancellationToken).ConfigureAwait(false);
            using var buffer = new MemoryStream();
            await importedStream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            managedBytes = buffer.ToArray();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await ManagedWorkspaceFileCleanup.TryDeleteAsync(_fileStore, imported.WorkspaceRelativePath).ConfigureAwait(false);
            return DesignStageResult.Failure($"The slot image could not be reviewed. {exception.Message}", BuildState(snapshot, item.Id));
        }

        var assetId = _newId();
        var now = _clock();
        var asset = new Asset(
            assetId,
            item.StoreId,
            Path.GetFileName(sourcePath),
            null,
            AssetKind.ExportedImage,
            imported.WorkspaceRelativePath,
            imported.OriginalSourcePath,
            isMissing: false,
            isArchived: false,
            now,
            now,
            "{}");
        var link = new AssetLink(assetId, WorkspaceEntityKind.Item, item.Id);
        var reviewTarget = new ContentRiskReviewTarget(assetId, ContentRiskOwnerKind.Asset, ContentRiskContentKind.Image, "design.asset");
        var review = ContentRiskReview.Unreviewed(reviewTarget, ContentRiskFingerprint.ForImage(reviewTarget, managedBytes));

        // Update slot assignment with new asset and remove old asset if replacing
        var updatedAssignments = snapshot.DesignSlotAssignments
            .Where(a => !(a.RowId == rowId && a.DesignAreaId == designAreaId))
            .Concat([new DesignSlotAssignment(rowId, designAreaId, assetId)])
            .ToArray();

        var updatedAssets = new List<Asset>(snapshot.Assets) { asset };
        var updatedLinks = new List<AssetLink>(snapshot.AssetLinks) { link };

        // Handle old asset removal
        if (oldAssetId is not null)
        {
            var oldAsset = snapshot.Assets.SingleOrDefault(a => a.Id == oldAssetId);
            var preserveGenerated = oldAsset is not null && _provenanceCodec.TryDeserialize(oldAsset.MetadataJson, out _);
            if (oldAsset is not null && !preserveGenerated)
            {
                updatedAssets.RemoveAll(a => a.Id == oldAssetId);
                updatedLinks.RemoveAll(l => l.AssetId == oldAssetId);
            }
        }

        var updated = snapshot with
        {
            DesignSlotAssignments = updatedAssignments,
            Assets = updatedAssets,
            AssetLinks = updatedLinks,
            ContentRiskReviews = [.. snapshot.ContentRiskReviews.Where(existing => existing.Target != reviewTarget && (oldAssetId is null || existing.Target.OwnerId != oldAssetId)), review]
        };

        try
        {
            await _repository.SaveAsync(updated, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            var cleanup = await ManagedWorkspaceFileCleanup.TryDeleteAsync(_fileStore, imported.WorkspaceRelativePath).ConfigureAwait(false);
            ManagedWorkspaceFileCleanup.PreserveDiagnostic(exception, cleanup, "Design slot image import");
            if (exception is OperationCanceledException)
            {
                throw;
            }

            return DesignStageResult.Failure(
                $"The slot image could not be persisted. {exception.Message}{ManagedWorkspaceFileCleanup.FailureMessage(cleanup)}",
                BuildState(snapshot, item.Id));
        }

        // Best-effort old file cleanup
        if (oldAssetId is not null)
        {
            var oldAsset = snapshot.Assets.SingleOrDefault(a => a.Id == oldAssetId);
            var preserveGenerated = oldAsset is not null && _provenanceCodec.TryDeserialize(oldAsset.MetadataJson, out _);
            if (oldAsset is not null && !preserveGenerated)
            {
                _fileStore.TryDelete(oldAsset.WorkspaceRelativePath);
            }
        }

        await InvalidateMockupsAsync(
            item.Id,
            oldAssetId is Guid previousAssetId ? new HashSet<Guid> { previousAssetId } : null,
            oldAssetId is null,
            cancellationToken).ConfigureAwait(false);
        if (_contentRiskReviews is not null)
        {
            try
            {
                await _contentRiskReviews.ReviewImageAsync(reviewTarget, "image/png", managedBytes, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // The persisted Unreviewed state remains visible when advisory review cannot run.
            }
        }

        return DesignStageResult.Success(BuildState(updated, item.Id));
    }

    private async Task<DesignStageResult> SaveDesignMutationAsync(
        WorkspaceSnapshot updated,
        Guid itemId,
        CancellationToken cancellationToken)
    {
        await _repository.SaveAsync(updated, cancellationToken).ConfigureAwait(false);
        await InvalidateMockupsAsync(itemId, null, true, cancellationToken).ConfigureAwait(false);
        return DesignStageResult.Success(BuildState(updated, itemId));
    }

    private async Task InvalidateMockupsAsync(
        Guid itemId,
        IReadOnlySet<Guid>? sourceDesignAssetIds,
        bool invalidateAll,
        CancellationToken cancellationToken)
    {
        if (_mockupInvalidation is null)
        {
            return;
        }

        var result = await _mockupInvalidation
            .InvalidateAsync(itemId, sourceDesignAssetIds, invalidateAll, cancellationToken)
            .ConfigureAwait(false);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(result.Error ?? "Generated mockups could not be invalidated.");
        }
    }

    private async Task<ArtworkSourceResolution> ResolveArtworkSlotAsync(
        Guid itemId,
        Guid rowId,
        Guid designAreaId,
        bool requireEditable,
        CancellationToken cancellationToken)
    {
        var snapshot = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);
        var item = snapshot.Items.SingleOrDefault(candidate => candidate.Id == itemId);
        if (item is null)
            return ArtworkSourceResolution.Failure("Item was not found.", snapshot);

        if (requireEditable)
        {
            var editDecision = ItemWorkflowPolicy.CanPerformOperation(item, ItemOperationKind.DesignStage);
            if (!editDecision.IsAllowed)
                return ArtworkSourceResolution.Failure(editDecision.Reason, snapshot);
        }

        if (!snapshot.DesignVariantRows.Any(row => row.Id == rowId && row.ItemId == itemId))
            return ArtworkSourceResolution.Failure("The artwork row does not belong to this Item.", snapshot);

        var assignment = snapshot.DesignSlotAssignments.SingleOrDefault(value => value.RowId == rowId && value.DesignAreaId == designAreaId);
        if (assignment?.AssetId is not Guid assetId)
            return ArtworkSourceResolution.Failure("The Design slot has no artwork assigned.", snapshot);

        var asset = snapshot.Assets.SingleOrDefault(value => value.Id == assetId);
        if (asset is null
            || !snapshot.AssetLinks.Any(link => link.AssetId == assetId && link.EntityKind == WorkspaceEntityKind.Item && link.EntityId == itemId))
            return ArtworkSourceResolution.Failure("The managed artwork is not attached to this Item.", snapshot);
        if (asset.Kind != AssetKind.ExportedImage || !Path.GetExtension(asset.Name).Equals(".png", StringComparison.OrdinalIgnoreCase))
            return ArtworkSourceResolution.Failure("Only final Design PNG artwork can be adjusted.", snapshot);
        if (asset.IsMissing || !_fileStore.Exists(asset.WorkspaceRelativePath))
            return ArtworkSourceResolution.Failure("The managed artwork is missing from workspace storage.", snapshot);

        return ArtworkSourceResolution.Success(snapshot, item, asset);
    }

    private async Task<byte[]> ReadAssetBytesAsync(Asset asset, CancellationToken cancellationToken)
    {
        await using var stream = await _fileStore.OpenReadAsync(asset.WorkspaceRelativePath, cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        return buffer.ToArray();
    }

    private async Task CleanupStagedArtworkFilesAsync(params ManagedWorkspaceFile?[] files)
    {
        if (_outputStore is null) return;
        foreach (var file in files)
        {
            if (file is not null)
                await ManagedWorkspaceFileCleanup.TryDeleteAsync(_outputStore, file.WorkspaceRelativePath).ConfigureAwait(false);
        }
    }

    private static string BuildBeforeAdjustmentName(string sourceName, DateTimeOffset timestamp)
    {
        var baseName = Path.GetFileNameWithoutExtension(sourceName);
        if (string.IsNullOrWhiteSpace(baseName)) baseName = "artwork";
        return $"Before adjustment - {baseName} - {timestamp:yyyyMMdd-HHmmss-fff}.png";
    }

    private sealed record ArtworkSourceResolution(
        bool Succeeded,
        string? Error,
        WorkspaceSnapshot? Snapshot,
        Item? Item,
        Asset? Asset)
    {
        public static ArtworkSourceResolution Success(WorkspaceSnapshot snapshot, Item item, Asset asset) =>
            new(true, null, snapshot, item, asset);

        public static ArtworkSourceResolution Failure(string error, WorkspaceSnapshot snapshot) =>
            new(false, string.IsNullOrWhiteSpace(error) ? "The managed artwork is unavailable." : error, snapshot, null, null);
    }

    private DesignStageState BuildState(WorkspaceSnapshot snapshot, Guid itemId)
    {
        var item = snapshot.Items.SingleOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return new DesignStageState(itemId, true, "Item was not found.", null, null, null, null, [], [], [], [], []);
        }

        var editDecision = ItemWorkflowPolicy.CanPerformOperation(item, ItemOperationKind.DesignStage);
        var store = snapshot.Stores.SingleOrDefault(s => s.Id == item.StoreId);

        var config = snapshot.ItemListingConfigurations.SingleOrDefault(c => c.ItemId == itemId);
        var itemMetadata = ItemMetadataCodec.ParseMetadata(item.MetadataJson);
        var isDesignTriangleComplete = DesignTriangleScore.FromValues(
            itemMetadata.GetValueOrDefault(ItemMetadataCodec.ConceptIdeaKey),
            itemMetadata.GetValueOrDefault(ItemMetadataCodec.PhraseKey),
            itemMetadata.GetValueOrDefault(ItemMetadataCodec.GraphicDirectionKey)) == 100;
        var defaultRow = snapshot.DesignVariantRows.SingleOrDefault(value => value.ItemId == itemId && value.IsDefault);
        var hasDefaultRowWithSelectedColor = defaultRow is not null;

        // The legacy offering projection retains archived rows so existing external
        // references remain valid. The Design selector is for new active choices only,
        // so once a store has a normalized catalog, expose only active normalized rows.
        var storeProductIds = snapshot.StoreProducts
            .Where(p => p.StoreId == item.StoreId)
            .Select(p => p.Id)
            .ToHashSet();
        var normalizedStoreOfferings = snapshot.BlueprintOfferings
            .Where(offering => offering.StoreId == item.StoreId)
            .ToArray();
        var hasNormalizedCatalog = snapshot.Blueprints.Any(blueprint => blueprint.StoreId == item.StoreId)
            || normalizedStoreOfferings.Length > 0;
        var activeBlueprintIds = snapshot.Blueprints
            .Where(blueprint => blueprint.StoreId == item.StoreId && !blueprint.IsArchived)
            .Select(blueprint => blueprint.Id)
            .ToHashSet();
        var activeNormalizedOfferingIds = normalizedStoreOfferings
            .Where(offering => !offering.IsArchived && activeBlueprintIds.Contains(offering.BlueprintId))
            .Select(offering => offering.Id)
            .ToHashSet();
        var availableOfferings = snapshot.FulfillmentOfferings
            .Where(o => storeProductIds.Contains(o.StoreProductId))
            .Where(o => !hasNormalizedCatalog || activeNormalizedOfferingIds.Contains(o.Id))
            .ToArray();
        var recoveryOfferings = availableOfferings
            .Where(offering => activeNormalizedOfferingIds.Contains(offering.Id))
            .ToArray();

        var configuredOffering = config?.OfferingId is Guid configuredOfferingId
            ? snapshot.FulfillmentOfferings.SingleOrDefault(offering =>
                offering.Id == configuredOfferingId && storeProductIds.Contains(offering.StoreProductId))
            : null;
        var configuredOfferingIsStale = config is not null
            && IsStaleConfiguration(snapshot, item, config.OfferingId);
        if (configuredOfferingIsStale && configuredOffering is not null)
        {
            // Preserve an existing Item relationship for review, but do not make
            // an offering that is no longer active a new selectable choice.
            availableOfferings = [.. availableOfferings, configuredOffering];
        }

        var isReadOnly = store is { IsArchived: true }
            || !editDecision.IsAllowed
            || configuredOfferingIsStale;
        var readOnlyReason = isReadOnly
            ? store is { IsArchived: true }
                ? "This item's Store is archived and its Design stage is read-only."
                : !editDecision.IsAllowed
                    ? editDecision.Reason
                    : "The selected listing configuration is no longer active; existing Design data is read-only."
            : string.Empty;

        // Product Color belongs to Listing. Design only carries artwork variants and
        // the Offering context required to define compatible Design Areas.
        var configOfferingId = config?.OfferingId;
        IReadOnlyList<string> availableColors = [];
        IReadOnlyList<string> selectedColors = [];

        // Rows with slots
        var rows = snapshot.DesignVariantRows
            .Where(r => r.ItemId == itemId)
            .OrderBy(r => r.SortOrder)
            .Select(r =>
            {
                IReadOnlyList<string> colorValues = [];

                var areaIds = configOfferingId is not null
                    ? PlaceholderIdsForOffering(snapshot, configOfferingId.Value)
                    : [];

                var slots = areaIds.Select(areaId =>
                {
                    var area = snapshot.DesignAreas.Single(a => a.Id == areaId);
                    var assignment = snapshot.DesignSlotAssignments
                        .SingleOrDefault(a => a.RowId == r.Id && a.DesignAreaId == areaId);
                    var asset = assignment?.AssetId is not null
                        ? snapshot.Assets.SingleOrDefault(a => a.Id == assignment.AssetId)
                        : null;

                    var normalizedPlaceholder = snapshot.OfferingPlaceholders.SingleOrDefault(placeholder => placeholder.Id == areaId);
                    return new DesignSlotSummary(
                        areaId,
                        area.Name,
                        assignment?.AssetId,
                        ResolveThumbnailPath(asset),
                        asset?.IsMissing ?? false,
                        asset is not null && !asset.IsMissing,
                        asset is not null && !asset.IsMissing)
                    {
                        Position = normalizedPlaceholder?.Position ?? area.Position,
                        DecorationMethod = normalizedPlaceholder?.DecorationMethod ?? area.DecorationMethod,
                        Width = normalizedPlaceholder?.Width ?? area.Width,
                        Height = normalizedPlaceholder?.Height ?? area.Height,
                        ContentRiskReview = assignment?.AssetId is Guid assignedAssetId
                            ? snapshot.ContentRiskReviews.FirstOrDefault(review =>
                                review.Target.OwnerKind == ContentRiskOwnerKind.Asset
                                && review.Target.OwnerId == assignedAssetId
                                && review.Target.Role == "design.asset")
                            : null
                    };
                }).ToArray();

                return new DesignRowSummary(r.Id, r.IsDefault, r.SortOrder, colorValues, slots)
                {
                    ContrastIntent = r.ContrastIntent
                };
            }).ToArray();

        var supportingImages = ListSupportingImages(snapshot, itemId);

        var normalizedConfiguredOffering = configOfferingId is Guid normalizedConfiguredOfferingId
            ? normalizedStoreOfferings.SingleOrDefault(offering => offering.Id == normalizedConfiguredOfferingId)
            : null;
        var selectedOfferingReadiness = normalizedConfiguredOffering is { IsArchived: false }
            ? OfferingReadinessBuilder.Build(snapshot, normalizedConfiguredOffering)
            : null;
        var offeringName = configuredOffering?.Name ?? normalizedConfiguredOffering?.Name;
        var staleConfigurationDisplayName = configOfferingId is Guid staleOfferingId
            ? offeringName ?? $"Unavailable offering ({staleOfferingId})"
            : null;

        var offeringKind = configuredOffering?.Kind;

        var offeringProviderName = configuredOffering?.ProviderName;

        var state = new DesignStageState(
            itemId,
            isReadOnly,
            readOnlyReason,
            configOfferingId,
            offeringName,
            offeringKind,
            offeringProviderName,
            availableOfferings,
            availableColors,
            selectedColors,
            rows,
            supportingImages);
        state = state with { CatalogPreviewColors = BuildCatalogPreviewColors(snapshot, itemId, configOfferingId) };

        var normalizedOfferings = snapshot.BlueprintOfferings
            .Where(offering => offering.StoreId == item.StoreId
                && !offering.IsArchived
                && activeBlueprintIds.Contains(offering.BlueprintId))
            .ToArray();
        var normalizedPlaceholders = configOfferingId is Guid selectedOfferingId
            ? snapshot.OfferingPlaceholders.Where(placeholder => placeholder.OfferingId == selectedOfferingId && !placeholder.IsArchived).ToArray()
            : [];
        if (normalizedPlaceholders.Length == 0 && configOfferingId is Guid legacyOfferingId)
        {
            normalizedPlaceholders = snapshot.DesignAreas
                .Where(area => area.FulfillmentOfferingId == legacyOfferingId)
                .Select(area => new OfferingPlaceholder(
                    area.Id,
                    area.FulfillmentOfferingId,
                    area.Name,
                    area.Description,
                    area.Position,
                    area.DecorationMethod,
                    area.Width,
                    area.Height,
                    area.VariantIds,
                    false,
                    area.CreatedAt,
                    area.UpdatedAt,
                    area.MetadataJson))
                .ToArray();
        }
        var activeArtworkAreaIds = configOfferingId is Guid activeOfferingId
            ? PlaceholderIdsForOffering(snapshot, activeOfferingId).ToHashSet()
            : [];
        var hasPersistedArtworkTargetPreference = itemMetadata.ContainsKey(ItemMetadataCodec.ArtworkTargetPreferenceKey);
        var persistedArtworkTargetId = hasPersistedArtworkTargetPreference
            && Guid.TryParse(itemMetadata.GetValueOrDefault(ItemMetadataCodec.ArtworkTargetIdKey), out var savedArtworkTargetId)
            && activeArtworkAreaIds.Contains(savedArtworkTargetId)
                ? savedArtworkTargetId
                : (Guid?)null;
        var persistedTransparentBackground = persistedArtworkTargetId is not null
            && bool.TryParse(itemMetadata.GetValueOrDefault(ItemMetadataCodec.ArtworkTransparentBackgroundKey), out var savedTransparentBackground)
                ? savedTransparentBackground
                : (bool?)null;
        var artworkContrast = Enum.TryParse<ArtworkContrast>(itemMetadata.GetValueOrDefault(ItemMetadataCodec.ArtworkContrastKey), out var savedArtworkContrast)
            && Enum.IsDefined(savedArtworkContrast)
                ? savedArtworkContrast
                : StoreArtworkSettingsCodec.GetDefaultArtworkContrast(store?.MetadataJson);
        var includeSllCompositionGuidance = bool.TryParse(itemMetadata.GetValueOrDefault(ItemMetadataCodec.ArtworkIncludeSllCompositionGuidanceKey), out var savedIncludeSllCompositionGuidance)
            && savedIncludeSllCompositionGuidance;
        var defaultArtworkAreaId = persistedArtworkTargetId
            ?? (normalizedConfiguredOffering?.PrimaryArtworkDesignAreaId is Guid primaryAreaId && activeArtworkAreaIds.Contains(primaryAreaId)
                ? primaryAreaId
                : (Guid?)null);
        var defaultArtworkPrompt = ArtworkPromptCompiler.BuildDefault(snapshot, item, defaultArtworkAreaId, artworkContrast, includeSllCompositionGuidance);
        var selectedNetworkCode = configOfferingId is Guid selectedId
            ? normalizedOfferings.SingleOrDefault(offering => offering.Id == selectedId)?.ProviderNetworkCode
            : null;
        var selectedBlueprintName = configOfferingId is Guid selectedOfferingIdForBlueprint
            ? snapshot.BlueprintOfferings.SingleOrDefault(offering => offering.Id == selectedOfferingIdForBlueprint)?.BlueprintId is Guid blueprintId
                ? snapshot.Blueprints.SingleOrDefault(blueprint => blueprint.Id == blueprintId)?.Name
                : null
            : null;
        var selectedArtworkStyle = Guid.TryParse(itemMetadata.GetValueOrDefault(ItemMetadataCodec.ArtworkStyleIdKey), out var savedArtworkStyleId)
            ? snapshot.ArtworkStyles.SingleOrDefault(value => value.Id == savedArtworkStyleId && value.WorkspaceId == store?.WorkspaceId)
            : null;
        var selectedArtworkStyleReferences = selectedArtworkStyle is null
            ? []
            : snapshot.ArtworkStyleReferences.Where(value => value.StyleId == selectedArtworkStyle.Id).ToArray();

        return state with
        {
            AvailableBlueprintOfferings = normalizedOfferings,
            AvailablePlaceholders = normalizedPlaceholders,
            SelectedProviderNetworkCode = selectedNetworkCode,
            SelectedBlueprintName = selectedBlueprintName,
            ProviderNetworkWarning = selectedNetworkCode is not null
                ? "Printify Choice is a Provider Network; the final Print Provider may vary."
                : null,
            PersistedArtworkTargetId = persistedArtworkTargetId,
            HasPersistedArtworkTargetPreference = hasPersistedArtworkTargetPreference,
            PersistedTransparentBackground = persistedTransparentBackground,
            DefaultArtworkPrompt = defaultArtworkPrompt,
            ArtworkPromptOverride = itemMetadata.GetValueOrDefault(ItemMetadataCodec.ArtworkPromptOverrideKey),
            ArtworkAdjustmentPrompt = itemMetadata.GetValueOrDefault(ItemMetadataCodec.ArtworkAdjustmentPromptKey),
            ArtworkContrast = artworkContrast,
            IncludeSllCompositionGuidance = includeSllCompositionGuidance,
            AvailableArtworkStyles = snapshot.ArtworkStyles.Where(value => value.WorkspaceId == store?.WorkspaceId).OrderBy(value => value.Title, StringComparer.OrdinalIgnoreCase).ToArray(),
            SelectedArtworkStyleId = selectedArtworkStyle?.Id,
            SelectedArtworkStyleReferenceCount = selectedArtworkStyleReferences.Length,
            MissingArtworkStyleReferenceCount = selectedArtworkStyleReferences.Count(value => !IsManagedFileAvailable(value.WorkspaceRelativePath)),
            IsDesignTriangleComplete = isDesignTriangleComplete,
            HasDefaultRowWithSelectedColor = hasDefaultRowWithSelectedColor,
            HasStaleConfiguration = configuredOfferingIsStale,
            SelectedOfferingReadiness = selectedOfferingReadiness,
            CanRecoverStaleConfiguration = configuredOfferingIsStale
                && store is { IsArchived: false }
                && editDecision.IsAllowed
                && recoveryOfferings.Length > 0,
            StaleConfigurationDisplayName = configuredOfferingIsStale ? staleConfigurationDisplayName : null,
            RecoveryGuidance = configuredOfferingIsStale
                ? recoveryOfferings.Length > 0
                    ? "Choose an active replacement from this Store to continue Design work."
                    : "No active replacement is available. Create or restore a Blueprint Offering in Store Editor."
                : string.Empty,
            RecoveryOfferings = configuredOfferingIsStale ? recoveryOfferings : []
        };
    }

    private bool IsManagedFileAvailable(string path)
    {
        try { return _fileStore.Exists(path); }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or IOException) { return false; }
    }

    private WorkspaceSnapshot ReplaceConfiguration(WorkspaceSnapshot snapshot, Item item, Guid offeringId)
    {
        var oldRows = snapshot.DesignVariantRows
            .Where(row => row.ItemId == item.Id)
            .Select(row => row.Id)
            .ToHashSet();
        var itemMetadata = ItemMetadataCodec.ParseMetadata(item.MetadataJson);
        itemMetadata.Remove(ItemMetadataCodec.ArtworkTargetIdKey);
        itemMetadata.Remove(ItemMetadataCodec.ArtworkTargetPreferenceKey);
        itemMetadata.Remove(ItemMetadataCodec.ArtworkTransparentBackgroundKey);
        var updatedItem = item with
        {
            MetadataJson = ItemMetadataCodec.SerializeMetadata(itemMetadata),
            UpdatedAt = _clock()
        };

        return snapshot with
        {
            Items = [.. snapshot.Items.Where(value => value.Id != item.Id), updatedItem],
            ItemListingConfigurations = [.. snapshot.ItemListingConfigurations.Where(value => value.ItemId != item.Id),
                new ItemListingConfiguration(item.Id, offeringId)],
            DesignSelectedColors = [.. snapshot.DesignSelectedColors.Where(value => value.ItemId != item.Id)],
            ListingColorSelections = [.. snapshot.ListingColorSelections.Where(value => value.ItemId != item.Id)],
            DesignVariantRows = [.. snapshot.DesignVariantRows.Where(value => value.ItemId != item.Id)],
            DesignVariantRowColors = [.. snapshot.DesignVariantRowColors.Where(value => !oldRows.Contains(value.RowId))],
            DesignSlotAssignments = [.. snapshot.DesignSlotAssignments.Where(value => !oldRows.Contains(value.RowId))]
        };
    }

    private WorkspaceSnapshot EnsureDefaultArtworkVariant(WorkspaceSnapshot snapshot, Guid itemId, Guid offeringId)
    {
        if (snapshot.DesignVariantRows.Any(value => value.ItemId == itemId && value.IsDefault)) return snapshot;

        var defaultVariant = new DesignVariantRow(_newId(), itemId, true, 0);
        var areaIds = PlaceholderIdsForOffering(snapshot, offeringId);
        return snapshot with
        {
            DesignVariantRows = [.. snapshot.DesignVariantRows, defaultVariant],
            DesignSlotAssignments = [.. snapshot.DesignSlotAssignments, .. areaIds.Select(areaId => new DesignSlotAssignment(defaultVariant.Id, areaId, null))]
        };
    }

    private static bool IsStaleConfiguration(WorkspaceSnapshot snapshot, Item item, Guid offeringId)
    {
        var storeProductIds = snapshot.StoreProducts
            .Where(product => product.StoreId == item.StoreId)
            .Select(product => product.Id)
            .ToHashSet();
        var compatibilityOfferingExists = snapshot.FulfillmentOfferings.Any(offering =>
            offering.Id == offeringId && storeProductIds.Contains(offering.StoreProductId));
        var normalizedStoreOfferings = snapshot.BlueprintOfferings
            .Where(offering => offering.StoreId == item.StoreId)
            .ToArray();
        var hasNormalizedCatalog = snapshot.Blueprints.Any(blueprint => blueprint.StoreId == item.StoreId)
            || normalizedStoreOfferings.Length > 0;

        if (!hasNormalizedCatalog)
        {
            return !compatibilityOfferingExists;
        }

        return !IsActiveNormalizedOfferingForStore(snapshot, item.StoreId, offeringId)
            || !compatibilityOfferingExists;
    }

    private static bool IsActiveNormalizedOfferingForStore(WorkspaceSnapshot snapshot, Guid storeId, Guid offeringId)
    {
        var offering = snapshot.BlueprintOfferings.SingleOrDefault(value => value.Id == offeringId);
        return offering is { IsArchived: false }
            && offering.StoreId == storeId
            && snapshot.Blueprints.Any(blueprint =>
                blueprint.Id == offering.BlueprintId
                && blueprint.StoreId == storeId
                && !blueprint.IsArchived);
    }

    private static bool HasSameStoreCompatibilityOffering(WorkspaceSnapshot snapshot, Guid storeId, Guid offeringId)
    {
        var storeProductIds = snapshot.StoreProducts
            .Where(product => product.StoreId == storeId)
            .Select(product => product.Id)
            .ToHashSet();
        return snapshot.FulfillmentOfferings.Any(offering =>
            offering.Id == offeringId && storeProductIds.Contains(offering.StoreProductId));
    }

    private IReadOnlyList<DesignSlotSummary> ListSupportingImages(WorkspaceSnapshot snapshot, Guid itemId)
    {
        return snapshot.AssetLinks
            .Where(l => l.EntityKind == WorkspaceEntityKind.Item && l.EntityId == itemId)
            .Select(l => snapshot.Assets.SingleOrDefault(a => a.Id == l.AssetId))
            .Where(a => a is not null)
            .Where(a => a!.Kind != AssetKind.ExportedImage || _provenanceCodec.TryDeserialize(a.MetadataJson, out _))
            .OrderByDescending(a => a!.Kind == AssetKind.ExportedImage ? a.CreatedAt : DateTimeOffset.MinValue)
            .Select(a => new DesignSlotSummary(
                a!.Id,
                a.Kind == AssetKind.ExportedImage && _provenanceCodec.TryDeserialize(a.MetadataJson, out var provenance)
                    ? $"Generated artwork · {provenance!.FinalSize.Width}×{provenance.FinalSize.Height}px"
                    : a.Name,
                a.Id,
                ResolveThumbnailPath(a),
                a.IsMissing,
                !a.IsMissing,
                !a.IsMissing)
            {
                IsGenerated = a.Kind == AssetKind.ExportedImage,
                ArtworkWarning = a.Kind == AssetKind.ExportedImage && _provenanceCodec.TryDeserialize(a.MetadataJson, out var generatedProvenance)
                    ? generatedProvenance!.Warnings?.FirstOrDefault()
                    : null,
                ContentRiskReview = snapshot.ContentRiskReviews.FirstOrDefault(review =>
                    review.Target.OwnerKind == ContentRiskOwnerKind.Asset
                    && review.Target.OwnerId == a.Id
                    && review.Target.Role == "design.asset")
            })
            .ToArray();
    }

    private static IReadOnlyList<DesignPreviewColorOption> BuildCatalogPreviewColors(
        WorkspaceSnapshot snapshot,
        Guid itemId,
        Guid? offeringId)
    {
        var item = snapshot.Items.SingleOrDefault(value => value.Id == itemId);
        if (item is null
            || offeringId is not Guid activeOfferingId
            || !snapshot.BlueprintOfferings.Any(offering => offering.Id == activeOfferingId
                && offering.StoreId == item.StoreId
                && !offering.IsArchived
                && snapshot.Blueprints.Any(blueprint => blueprint.Id == offering.BlueprintId
                    && blueprint.StoreId == item.StoreId
                    && !blueprint.IsArchived)))
            return [];

        var colorOptionIds = snapshot.OfferingOptions
            .Where(option => option.OfferingId == activeOfferingId && option.OptionKind == OptionKind.Color && !option.IsArchived)
            .Select(option => option.Id)
            .ToHashSet();
        var optionValues = snapshot.OfferingOptionValues
            .Where(value => value.OfferingId == activeOfferingId && colorOptionIds.Contains(value.OptionId) && !value.IsArchived)
            .ToDictionary(value => value.Id);

        return optionValues.Values
            .Select(value => new DesignPreviewColorOption(
                value.Id,
                value.Value,
                ReadApproximateHex(value.MetadataJson),
                value.SortOrder))
            .OrderBy(value => value.SortOrder)
            .ToArray();
    }

    private static string? ReadApproximateHex(string metadataJson)
    {
        try
        {
            using var document = JsonDocument.Parse(metadataJson);
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Name.Equals("hex", StringComparison.OrdinalIgnoreCase)
                    && property.Value.ValueKind == JsonValueKind.String
                    && property.Value.GetString() is { } hex
                    && hex is { Length: 7 or 4 }
                    && hex[0] == '#'
                    && hex[1..].All(Uri.IsHexDigit))
                    return hex;
            }
        }
        catch (JsonException)
        {
        }

        return null;
    }

    private static IReadOnlyList<Guid> PlaceholderIdsForOffering(WorkspaceSnapshot snapshot, Guid offeringId) =>
        snapshot.OfferingPlaceholders.Any(placeholder => placeholder.OfferingId == offeringId)
            ? snapshot.OfferingPlaceholders.Where(placeholder => placeholder.OfferingId == offeringId && !placeholder.IsArchived).Select(placeholder => placeholder.Id).ToArray()
            : DesignStagePolicy.AreaIdsForOffering(snapshot.DesignAreas, offeringId);

    private string? ResolveThumbnailPath(Asset? asset)
    {
        if (asset is null || asset.IsMissing) return null;
        // Let the file store own normalization and containment policy.
        return _fileStore.ResolvePath(asset.WorkspaceRelativePath);
    }

    private static bool IsPng(string path) =>
        Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase);
}
