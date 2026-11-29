using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using Avalonia.Media.Imaging;
using FusionCanvas.Application.DesignFiles;
using FusionCanvas.Application.Catalog;
using FusionCanvas.Domain.Products;
using FusionCanvas.Domain.Catalog;
using FusionCanvas.Application.AI;
using FusionCanvas.Application.Listings;
using FusionCanvas.App.DocumentWindow;
using FusionCanvas.App;

namespace FusionCanvas.App.StageTools;




public sealed class DesignStageToolViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly IDesignStageService _designStageService;
    private string _readOnlyReason = string.Empty;
    private bool _isReadOnly;
    private bool _isBusy;
    private bool _hasConfiguration;
    private bool _isDesignTriangleComplete;
    private bool _hasDefaultRowWithSelectedColor;
    private string _configPrompt = "Select a listing configuration to begin.";
    private bool _showPreviewDialog;
    private bool _showColorRemovalDialog;
    private GlobalColorRemovalViewModel? _colorRemoval;
    private Guid _previewAssetId;
    private Stream? _previewStream;
    private Bitmap? _previewBitmap;
    private Guid _previewRowId;
    private Guid _previewDesignAreaId;
    private bool _isFinalArtworkPreview;
    private ArtworkImageInspection? _artworkInspection;
    private ArtworkPixelRectangle? _draftArtworkBounds;
    private bool _isArtworkAdjustmentMode;
    private bool _isArtworkAdjustmentDirty;
    private string _previewStatusMessage = string.Empty;
    private string? _errorMessage;
    private string _noConfigMessage = "No listing configuration selected. Select a configuration from the offerings below to show the design slot grid.";
    private Guid _itemId;
    private FulfillmentOffering? _selectedOffering;
    private Guid? _selectedOfferingId;
    private string? _selectedOfferingName;
    private string? _selectedBlueprintName;
    private string? _providerNetworkWarning;
    private PendingRemovalAction? _pendingRemoval;
    private bool _isRemovalConfirmationVisible;
    private string _removalConfirmationMessage = string.Empty;
    private long _loadGeneration;
    private bool _isApplyingState;
    private readonly IArtworkGenerationService? _artworkGenerationService;
    private readonly IAiConfigurationProvider? _aiConfiguration;
    private CancellationTokenSource? _artworkCts;
    private readonly SemaphoreSlim _artworkPreferenceSaveGate = new(1, 1);
    private bool _isArtworkBusy;
    private Guid? _selectedArtworkTargetId;
    private ArtworkStyleOption? _selectedArtworkStyle;
    private bool _transparentBackground;
    private ArtworkContrast _artworkContrast = ArtworkContrast.DarkOnLight;
    private bool _includeSllCompositionGuidance;
    private string? _defaultArtworkPrompt;
    private string? _artworkPromptOverride;
    private string _artworkPrompt = string.Empty;
    private string _artworkAdjustmentPrompt = string.Empty;
    private IReadOnlyList<AiImageEndpointCapabilities> _artworkEndpoints = [];
    private bool _artworkCapabilitiesLoaded;
    private string? _artworkCapabilityMessage;
    private long _artworkAvailabilityGeneration;
    private long _artworkOperationGeneration;
    private bool _hasStaleConfiguration;
    private bool _canRecoverStaleConfiguration;
    private string? _staleConfigurationDisplayName;
    private string _recoveryGuidance = string.Empty;
    private FulfillmentOffering? _selectedRecoveryOffering;
    private FulfillmentOffering? _pendingRecoveryOffering;
    private bool _isRecoveryConfirmationVisible;
    private OfferingMigrationPreview? _pendingListingMigration;
    private string _recoveryConfirmationMessage = string.Empty;
    private bool _canEditContext;
    private bool _isDisposed;
    private OfferingReadinessSummary? _offeringReadiness;
    private readonly IGlobalColorRemovalService? _globalColorRemovalService;
    private IReadOnlyList<DesignPreviewColorOption> _listingPreviewColors = [];

    public DesignStageToolViewModel(
        IDesignStageService designStageService,
        IArtworkGenerationService? artworkGenerationService = null,
        IAiConfigurationProvider? aiConfiguration = null,
        IGlobalColorRemovalService? globalColorRemovalService = null)
    {
        _designStageService = designStageService ?? throw new ArgumentNullException(nameof(designStageService));
        _artworkGenerationService = artworkGenerationService;
        _aiConfiguration = aiConfiguration;
        _globalColorRemovalService = globalColorRemovalService;
        GenerateArtworkCommand = new RelayCommand(_ => _ = GenerateArtworkAsync(), () => CanGenerateArtwork);
        AdjustExistingArtworkCommand = new RelayCommand(_ => _ = GenerateArtworkAsync(editExistingArtwork: true), () => CanAdjustExistingArtwork);
        ResetArtworkPromptCommand = new RelayCommand(_ => _ = ResetArtworkPromptAsync(), () => CanResetArtworkPrompt);
        CancelArtworkCommand = new RelayCommand(_ => _artworkCts?.Cancel(), () => IsArtworkBusy);
        ConfirmListingMigrationCommand = new RelayCommand(_ => _ = ConfirmListingMigrationAsync(), () => IsListingMigrationReviewVisible && !IsBusy);
        CancelListingMigrationCommand = new RelayCommand(_ => _ = CancelListingMigrationAsync(), () => IsListingMigrationReviewVisible && !IsBusy);
        AddArtworkVariantCommand = new RelayCommand(_ => _ = AddArtworkVariantAsync(), () => HasConfiguration && !IsReadOnly && !IsBusy);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    // --- Configuration ---
    public bool HasConfiguration
    {
        get => _hasConfiguration;
        private set
        {
            if (_hasConfiguration == value) return;
            _hasConfiguration = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowsUnconfiguredState));
            OnPropertyChanged(nameof(ShowsConfiguredState));
            OnPropertyChanged(nameof(CanGenerateArtwork));
            GenerateArtworkCommand.NotifyCanExecuteChanged();
            AddArtworkVariantCommand.NotifyCanExecuteChanged();
        }
    }

    public bool HasStaleConfiguration
    {
        get => _hasStaleConfiguration;
        private set
        {
            if (_hasStaleConfiguration == value) return;
            _hasStaleConfiguration = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowsUnconfiguredState));
            OnPropertyChanged(nameof(ShowsConfiguredState));
        }
    }

    public bool ShowsUnconfiguredState => !HasConfiguration && !HasStaleConfiguration;

    public bool ShowsConfiguredState => HasConfiguration && !HasStaleConfiguration;

    public bool CanRecoverStaleConfiguration
    {
        get => _canRecoverStaleConfiguration;
        private set
        {
            if (_canRecoverStaleConfiguration == value) return;
            _canRecoverStaleConfiguration = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanChooseRecoveryOffering));
        }
    }

    public bool CanChooseRecoveryOffering => CanRecoverStaleConfiguration && !IsBusy;

    public string? StaleConfigurationDisplayName
    {
        get => _staleConfigurationDisplayName;
        private set
        {
            if (_staleConfigurationDisplayName == value) return;
            _staleConfigurationDisplayName = value;
            OnPropertyChanged();
        }
    }

    public string RecoveryGuidance
    {
        get => _recoveryGuidance;
        private set
        {
            if (_recoveryGuidance == value) return;
            _recoveryGuidance = value;
            OnPropertyChanged();
        }
    }

    public FulfillmentOffering? SelectedRecoveryOffering
    {
        get => _selectedRecoveryOffering;
        set
        {
            if (_selectedRecoveryOffering?.Id == value?.Id) return;
            _selectedRecoveryOffering = value;
            OnPropertyChanged();
            if (value is not null && !_isApplyingState)
            {
                RequestStaleConfigurationRecovery(value);
            }
        }
    }

    public bool IsRecoveryConfirmationVisible
    {
        get => _isRecoveryConfirmationVisible;
        private set
        {
            if (_isRecoveryConfirmationVisible == value) return;
            _isRecoveryConfirmationVisible = value;
            OnPropertyChanged();
        }
    }

    public bool IsListingMigrationReviewVisible => _pendingListingMigration is not null;
    public string ListingMigrationReviewSummary => _pendingListingMigration is not { } migration ? string.Empty :
        $"Move {migration.SourceOfferingName} → {migration.DestinationOfferingName}?\n" +
        $"{migration.MatchedVariantCount} of {migration.VariantCount} destination Variants have exact matches; {migration.UnmatchedDestinationVariantCount} need new prices and costs. " +
        "Prior shipping terms will be kept in history; the new setup starts with blank shipping terms.\n" + migration.ResetSummary;

    public string RecoveryConfirmationMessage
    {
        get => _recoveryConfirmationMessage;
        private set
        {
            if (_recoveryConfirmationMessage == value) return;
            _recoveryConfirmationMessage = value;
            OnPropertyChanged();
        }
    }

    public string ConfigPrompt
    {
        get => _configPrompt;
        set { _configPrompt = value; OnPropertyChanged(); }
    }

    public FulfillmentOffering? SelectedOffering
    {
        get => _selectedOffering;
        set
        {
            if (_pendingListingMigration is not null && !_isApplyingState) return;
            if (_selectedOffering?.Id != value?.Id)
            {
                _selectedOffering = value;
                OnPropertyChanged();
                if (value is not null && !_isApplyingState)
                {
                    InvalidateArtworkOperation();
                    Interlocked.Increment(ref _loadGeneration);
                    _ = PersistSelectedOfferingAsync(value.Id);
                }
            }
        }
    }

    public Guid? SelectedOfferingId
    {
        get => _selectedOfferingId;
        private set { _selectedOfferingId = value; OnPropertyChanged(); }
    }

    public string? SelectedOfferingName
    {
        get => _selectedOfferingName;
        private set { _selectedOfferingName = value; OnPropertyChanged(); OnPropertyChanged(nameof(SelectedOfferingStatus)); }
    }

    public string? SelectedBlueprintName
    {
        get => _selectedBlueprintName;
        private set { _selectedBlueprintName = value; OnPropertyChanged(); }
    }

    public string? ProviderNetworkWarning
    {
        get => _providerNetworkWarning;
        private set { _providerNetworkWarning = value; OnPropertyChanged(); }
    }

    public string? SelectedOfferingStatus
    {
        get
        {
            if (_selectedOfferingId is null) return null;
            var offering = AvailableOfferings.SingleOrDefault(o => o.Id == _selectedOfferingId);
            if (offering is null) return null;
            return offering.Kind == FulfillmentKind.PrintifyChoiceNetwork
                ? "Printify Choice network"
                : offering.ProviderName is not null
                    ? $"Fixed provider: {offering.ProviderName}"
                    : null;
        }
    }

    public string NoConfigMessage
    {
        get => _noConfigMessage;
        set { _noConfigMessage = value; OnPropertyChanged(); }
    }

    public bool IsReadOnly
    {
        get => _isReadOnly;
        private set
        {
            if (_isReadOnly == value) return;
            _isReadOnly = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanGenerateArtwork));
            OnPropertyChanged(nameof(CanAdjustExistingArtwork));
            OnPropertyChanged(nameof(CanResetArtworkPrompt));
            NotifyArtworkPreviewState();
            GenerateArtworkCommand.NotifyCanExecuteChanged();
            AdjustExistingArtworkCommand.NotifyCanExecuteChanged();
            ResetArtworkPromptCommand.NotifyCanExecuteChanged();
            AddArtworkVariantCommand.NotifyCanExecuteChanged();
        }
    }

    public string ReadOnlyReason
    {
        get => _readOnlyReason;
        set { _readOnlyReason = value; OnPropertyChanged(); }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (_isBusy == value) return;
            _isBusy = value;
            OnPropertyChanged();
            NotifyArtworkPreviewState();
            OnPropertyChanged(nameof(CanChooseRecoveryOffering));
            ConfirmListingMigrationCommand.NotifyCanExecuteChanged();
            CancelListingMigrationCommand.NotifyCanExecuteChanged();
            AddArtworkVariantCommand.NotifyCanExecuteChanged();
        }
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        set { _errorMessage = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasErrorMessage)); }
    }
    public bool HasErrorMessage => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool ShowPreviewDialog
    {
        get => _showPreviewDialog;
        set { _showPreviewDialog = value; OnPropertyChanged(); }
    }

    public Guid PreviewAssetId
    {
        get => _previewAssetId;
        private set { _previewAssetId = value; OnPropertyChanged(); }
    }

    /// <summary>Bitmap for the large preview dialog. Disposed when preview is closed or replaced.</summary>
    public Bitmap? PreviewBitmap
    {
        get => _previewBitmap;
        private set { _previewBitmap = value; OnPropertyChanged(); }
    }

    public ArtworkPixelRectangle? ArtworkSourceBounds => _artworkInspection?.VisibleBounds;
    public ArtworkPixelRectangle? DraftArtworkBounds => _draftArtworkBounds;
    public int PreviewCanvasWidth => _artworkInspection?.CanvasWidth ?? 0;
    public int PreviewCanvasHeight => _artworkInspection?.CanvasHeight ?? 0;
    public double PreviewImageOpacity => IsArtworkAdjustmentMode ? 0 : 1;
    public bool IsFinalArtworkPreview => _isFinalArtworkPreview;
    public bool IsArtworkAdjustmentMode => _isArtworkAdjustmentMode;
    public bool IsArtworkAdjustmentDirty => _isArtworkAdjustmentDirty;
    public string PreviewStatusMessage
    {
        get => _previewStatusMessage;
        private set { if (_previewStatusMessage == value) return; _previewStatusMessage = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasPreviewStatusMessage)); }
    }
    public bool HasPreviewStatusMessage => !string.IsNullOrWhiteSpace(PreviewStatusMessage);
    public bool HasVisibleArtwork => _artworkInspection?.HasVisibleArtwork == true;
    public bool CanBeginArtworkAdjustment => IsFinalArtworkPreview && !IsReadOnly && !IsBusy && HasVisibleArtwork && !IsArtworkAdjustmentMode;
    public bool CanApplyArtworkAdjustment => IsFinalArtworkPreview && IsArtworkAdjustmentMode && IsArtworkAdjustmentDirty && !IsReadOnly && !IsBusy && DraftArtworkBounds is { IsFinitePositive: true };
    public bool CanCancelArtworkAdjustment => IsArtworkAdjustmentMode && !IsBusy;

    public Stream? PreviewStream
    {
        get => _previewStream;
        private set { _previewStream = value; OnPropertyChanged(); }
    }

    public bool ShowColorRemovalDialog
    {
        get => _showColorRemovalDialog;
        private set { _showColorRemovalDialog = value; OnPropertyChanged(); }
    }

    public GlobalColorRemovalViewModel? ColorRemoval => _colorRemoval;

    public async Task OpenColorRemovalAsync(Guid assetId, string sourceName, CancellationToken cancellationToken = default)
    {
        if (_globalColorRemovalService is null || _isDisposed || IsReadOnly || assetId == Guid.Empty)
        {
            ErrorMessage = "Global color removal is unavailable for this image.";
            return;
        }

        CloseColorRemovalDialog();
        var editor = new GlobalColorRemovalViewModel(
            _globalColorRemovalService,
            _itemId,
            assetId,
            sourceName,
            IsReadOnly,
            _listingPreviewColors);
        var source = await editor.LoadAsync(cancellationToken).ConfigureAwait(true);
        if (!source.Succeeded)
        {
            editor.Dispose();
            ErrorMessage = source.Error;
            return;
        }

        editor.Applied += OnColorRemovalApplied;
        _colorRemoval = editor;
        ShowColorRemovalDialog = true;
        OnPropertyChanged(nameof(ColorRemoval));
    }

    public void CloseColorRemovalDialog()
    {
        ShowColorRemovalDialog = false;
        if (_colorRemoval is null)
        {
            return;
        }

        _colorRemoval.Applied -= OnColorRemovalApplied;
        _colorRemoval.Cancel();
        _colorRemoval.Dispose();
        _colorRemoval = null;
        OnPropertyChanged(nameof(ColorRemoval));
    }

    // --- Removal confirmation ---

    public bool IsRemovalConfirmationVisible
    {
        get => _isRemovalConfirmationVisible;
        private set { _isRemovalConfirmationVisible = value; OnPropertyChanged(); }
    }

    public string RemovalConfirmationMessage
    {
        get => _removalConfirmationMessage;
        private set { _removalConfirmationMessage = value; OnPropertyChanged(); }
    }

    public void RequestRemoveSlotImage(Guid rowId, Guid designAreaId)
    {
        _pendingRemoval = new PendingRemovalAction(PendingRemovalKind.SlotImage, rowId, designAreaId, null);
        RemovalConfirmationMessage = "Remove this slot image? This cannot be undone.";
        IsRemovalConfirmationVisible = true;
    }

    public void RequestRemoveSupportingImage(Guid assetId)
    {
        _pendingRemoval = new PendingRemovalAction(PendingRemovalKind.SupportingImage, Guid.Empty, Guid.Empty, assetId);
        RemovalConfirmationMessage = "Remove this supporting image? This cannot be undone.";
        IsRemovalConfirmationVisible = true;
    }

    public void RequestRemoveSpecificRow(Guid rowId)
    {
        _pendingRemoval = new PendingRemovalAction(PendingRemovalKind.SpecificRow, rowId, Guid.Empty, null);
        RemovalConfirmationMessage = "Remove this specific row? Its colors will move back to the default row.";
        IsRemovalConfirmationVisible = true;
    }

    public async Task ConfirmPendingRemovalAsync(CancellationToken ct = default)
    {
        var pendingRemoval = _pendingRemoval;
        if (pendingRemoval is null || IsBusy || IsReadOnly) return;

        // Dismiss the confirmation as soon as the user confirms. A slow workspace
        // write should not leave a stale warning dialog on screen while removal runs.
        _pendingRemoval = null;
        IsRemovalConfirmationVisible = false;
        RemovalConfirmationMessage = string.Empty;
        IsBusy = true;
        try
        {
            DesignStageResult? result = null;
            switch (pendingRemoval.Kind)
            {
                case PendingRemovalKind.SlotImage:
                    result = await _designStageService.RemoveSlotImageAsync(_itemId, pendingRemoval.RowId, pendingRemoval.DesignAreaId, ct).ConfigureAwait(true);
                    break;
                case PendingRemovalKind.SupportingImage:
                    result = await _designStageService.RemoveSupportingImageAsync(_itemId, pendingRemoval.AssetId!.Value, ct).ConfigureAwait(true);
                    break;
                case PendingRemovalKind.SpecificRow:
                    result = await _designStageService.RemoveSpecificRowAsync(_itemId, pendingRemoval.RowId, ct).ConfigureAwait(true);
                    break;
            }
            ErrorMessage = result?.Error;
            if (result?.Succeeded == true)
            {
                await LoadAsync(_itemId, !IsReadOnly, ct).ConfigureAwait(true);
            }
        }
        finally
        {
            IsBusy = false;
            _pendingRemoval = null;
            IsRemovalConfirmationVisible = false;
            RemovalConfirmationMessage = string.Empty;
        }
    }

    public void CancelPendingRemoval()
    {
        _pendingRemoval = null;
        IsRemovalConfirmationVisible = false;
        RemovalConfirmationMessage = string.Empty;
    }

    // --- Collections ---
    public ObservableCollection<FulfillmentOffering> AvailableOfferings { get; } = [];
    public ObservableCollection<FulfillmentOffering> RecoveryOfferings { get; } = [];
    public ObservableCollection<DesignColorViewModel> AvailableColors { get; } = [];
    public ObservableCollection<DesignColorViewModel> SelectedColors { get; } = [];
    public ObservableCollection<DesignRowViewModel> Rows { get; } = [];
    public ObservableCollection<DesignSlotViewModel> SupportingImages { get; } = [];
    public ObservableCollection<ArtworkTargetOption> ArtworkTargets { get; } = [];
    public ObservableCollection<ArtworkStyleOption> ArtworkStyles { get; } = [];
    public event EventHandler? AddArtworkStyleRequested;

    public ArtworkStyleOption? SelectedArtworkStyle
    {
        get => _selectedArtworkStyle;
        set
        {
            if (_selectedArtworkStyle?.Id == value?.Id) return;
            _selectedArtworkStyle = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ArtworkStyleGuidance));
            OnPropertyChanged(nameof(ArtworkGenerationGuidance));
            OnPropertyChanged(nameof(CanGenerateArtwork));
            GenerateArtworkCommand.NotifyCanExecuteChanged();
            if (!_isApplyingState && value is not null)
                _ = SaveArtworkStyleSelectionAsync(value.Id);
        }
    }

    public void RequestAddArtworkStyle() => AddArtworkStyleRequested?.Invoke(this, EventArgs.Empty);

    public async Task SaveArtworkStyleSelectionAsync(Guid? styleId, CancellationToken cancellationToken = default)
    {
        if (_isApplyingState || _itemId == Guid.Empty || IsReadOnly) return;
        InvalidateArtworkOperation();
        var result = await _designStageService.SaveArtworkStyleSelectionAsync(_itemId, styleId, cancellationToken).ConfigureAwait(true);
        if (!result.Succeeded)
        {
            ErrorMessage = result.Error;
            await LoadAsync(_itemId, _canEditContext, cancellationToken).ConfigureAwait(true);
            return;
        }
        if (result.State is { } state)
        {
            _isApplyingState = true;
            try
            {
                RefreshArtworkStyles(state);
                _defaultArtworkPrompt = state.DefaultArtworkPrompt;
                if (_artworkPromptOverride is null)
                    ArtworkPrompt = _defaultArtworkPrompt ?? string.Empty;
                SelectedArtworkStyle = GetArtworkStyleOption(state);
            }
            finally { _isApplyingState = false; }
        }
        OnPropertyChanged(nameof(ArtworkGenerationGuidance));
        OnPropertyChanged(nameof(CanGenerateArtwork));
        GenerateArtworkCommand.NotifyCanExecuteChanged();
    }

    private ArtworkStyleOption GetArtworkStyleOption(DesignStageState state)
    {
        var selected = state.AvailableArtworkStyles.SingleOrDefault(style => style.Id == state.SelectedArtworkStyleId);
        if (selected is null) return ArtworkStyleOption.General;
        return new ArtworkStyleOption(selected.Id, selected.Title, selected.Description,
            state.SelectedArtworkStyleReferenceCount, state.MissingArtworkStyleReferenceCount);
    }

    private void RefreshArtworkStyles(DesignStageState state)
    {
        ArtworkStyles.Clear();
        ArtworkStyles.Add(ArtworkStyleOption.General);
        foreach (var style in state.AvailableArtworkStyles.OrderBy(value => value.Title, StringComparer.OrdinalIgnoreCase))
            ArtworkStyles.Add(new ArtworkStyleOption(style.Id, style.Title, style.Description,
                style.Id == state.SelectedArtworkStyleId ? state.SelectedArtworkStyleReferenceCount : 0,
                style.Id == state.SelectedArtworkStyleId ? state.MissingArtworkStyleReferenceCount : 0));
    }

    public string ArtworkStyleGuidance => SelectedArtworkStyle is { MissingReferenceCount: > 0 }
        ? $"{SelectedArtworkStyle.MissingReferenceCount} style reference image(s) are missing; generation is unavailable."
        : SelectedArtworkStyle is { Id: not null, ReferenceCount: <= 0 }
            ? "This style has no reference images; generation is unavailable."
            : SelectedArtworkStyle is { ReferenceCount: > 0 } selected && _artworkCapabilitiesLoaded && !HasCompatibleStyleEndpoint(selected.ReferenceCount)
                ? $"The selected image model cannot accept all {selected.ReferenceCount} style reference images. Choose a model with a higher image-reference limit or another style."
                : string.Empty;

    public Guid? SelectedArtworkTargetId
    {
        get => _selectedArtworkTargetId;
        set
        {
            if (_selectedArtworkTargetId == value) return;
            _selectedArtworkTargetId = value;
            OnPropertyChanged();
            var target = ArtworkTargets.SingleOrDefault(candidate => candidate.Id == value);
            if (!_isApplyingState)
            {
                InvalidateArtworkOperation();
                var recommendedTransparency = target?.RecommendsTransparency ?? false;
                if (_artworkCapabilitiesLoaded && !HasCompatibleArtworkEndpoint(transparentBackground: true))
                {
                    recommendedTransparency = false;
                }
                if (_transparentBackground != recommendedTransparency)
                {
                    _transparentBackground = recommendedTransparency;
                    OnPropertyChanged(nameof(TransparentBackground));
                }
                _ = PersistArtworkPreferencesAsync();
            }
            OnPropertyChanged(nameof(ArtworkGenerationGuidance));
            OnPropertyChanged(nameof(CanGenerateArtwork));
            OnPropertyChanged(nameof(CanAdjustExistingArtwork));
            OnPropertyChanged(nameof(ArtworkAdjustmentAvailabilityMessage));
            OnPropertyChanged(nameof(HasCurrentArtwork));
            OnPropertyChanged(nameof(CanUseTransparentBackground));
            GenerateArtworkCommand.NotifyCanExecuteChanged();
            AdjustExistingArtworkCommand.NotifyCanExecuteChanged();
        }
    }

    public bool TransparentBackground
    {
        get => _transparentBackground;
        set
        {
            if (value && _artworkCapabilitiesLoaded && !HasCompatibleArtworkEndpoint(transparentBackground: true))
                value = false;
            if (_transparentBackground == value) return;
            _transparentBackground = value;
            OnPropertyChanged();
            if (!_isApplyingState)
            {
                InvalidateArtworkOperation();
                _ = PersistArtworkPreferencesAsync();
            }
        }
    }

    public string ArtworkGenerationGuidance
    {
        get
        {
            if (!HasConfiguration)
            {
                return "Select a Listing Configuration to choose an artwork target.";
            }

            if (ArtworkTargets.Count == 0)
            {
                return "Configure an active Design Area and optional primary in Store setup before generating artwork.";
            }

            if (SelectedArtworkTargetId is null)
            {
                return "Choose a Design Area before generating artwork.";
            }

            if (!string.IsNullOrWhiteSpace(ArtworkStyleGuidance))
            {
                return ArtworkStyleGuidance;
            }

            if (!_artworkCapabilitiesLoaded)
            {
                return "Checking the selected image model's endpoint capabilities…";
            }

            if (!HasCompatibleArtworkEndpoint(transparentBackground: false))
            {
                return _artworkCapabilityMessage ?? "The selected image model has no endpoint compatible with this target and privacy policy. Review Artwork AI Settings.";
            }

            var readiness = EvaluateArtworkReadiness();
            if (!readiness.IsReady)
            {
                return readiness.Blockers[0];
            }

            if (!CanUseTransparentBackground)
            {
                return "The selected image model supports opaque artwork for this target; transparent background is unavailable.";
            }

            return "Generation uses the current Concept triangle and does not upload Supporting Images automatically.";
        }
    }

    public int ReadyMockupTemplateCount => _offeringReadiness?.ReadyMockupTemplateCount ?? 0;

    public string OfferingReadinessSummary => _offeringReadiness is null
        ? "Catalog readiness is not available for this legacy configuration."
        : _offeringReadiness.Status switch
        {
            OfferingReadinessStatus.ReadyForMockupGeneration => $"{ReadyMockupTemplateCount} Mockup Template{(ReadyMockupTemplateCount == 1 ? string.Empty : "s")} ready for mockup generation. Item Colors and Design artwork are still configured separately.",
            OfferingReadinessStatus.NeedsAttention => "Mockup Templates need attention before they can be used.",
            _ => "Catalog setup is incomplete. Complete the named prerequisites before continuing."
        };

    public IReadOnlyList<string> OfferingReadinessGuidance => _offeringReadiness?.Issues
        .Select(OfferingReadinessMessageTranslator.Translate)
        .ToArray() ?? [];

    public bool HasOfferingReadinessGuidance => OfferingReadinessGuidance.Count > 0;
    public bool HasOfferingReadiness => _offeringReadiness is not null;

    public bool IsArtworkBusy
    {
        get => _isArtworkBusy;
        private set { if (_isArtworkBusy == value) return; _isArtworkBusy = value; OnPropertyChanged(); OnPropertyChanged(nameof(CanGenerateArtwork)); OnPropertyChanged(nameof(CanAdjustExistingArtwork)); GenerateArtworkCommand.NotifyCanExecuteChanged(); AdjustExistingArtworkCommand.NotifyCanExecuteChanged(); CancelArtworkCommand.NotifyCanExecuteChanged(); }
    }

    public bool CanGenerateArtwork => _artworkGenerationService is not null && !IsArtworkBusy
        && string.IsNullOrWhiteSpace(ArtworkStyleGuidance) && EvaluateArtworkReadiness().IsReady;
    public bool HasCurrentArtwork => CurrentDefaultArtworkSlot()?.AssetId is Guid;
    public bool CanAdjustExistingArtwork => _artworkGenerationService is not null
        && !IsReadOnly && !IsArtworkBusy && SelectedArtworkTargetId is Guid targetId
        && HasCurrentArtwork
        && !string.IsNullOrWhiteSpace(ArtworkAdjustmentPrompt)
        && HasCompatibleArtworkEndpoint(transparentBackground: false, requireInputReference: true)
        && EvaluateArtworkReadiness().IsReady;
    public string ArtworkAdjustmentAvailabilityMessage
    {
        get
        {
            if (IsReadOnly) return ReadOnlyReason;
            if (SelectedArtworkTargetId is null) return "Choose a Design Area before adjusting artwork.";
            if (!HasCurrentArtwork) return "Assign final artwork to the selected Design Area before adjusting it.";
            if (string.IsNullOrWhiteSpace(ArtworkAdjustmentPrompt)) return "Enter adjustment instructions to edit the selected artwork.";
            if (!_artworkCapabilitiesLoaded) return "Checking whether the selected image model supports image editing…";
            if (!HasCompatibleArtworkEndpoint(transparentBackground: false, requireInputReference: true))
                return "The selected image model endpoint does not advertise image-reference support for editing.";
            return ArtworkGenerationGuidance;
        }
    }
    public bool CanUseTransparentBackground => !IsReadOnly && HasCompatibleArtworkEndpoint(transparentBackground: true);
    public string ArtworkProgress => IsArtworkBusy ? "Generating or adjusting artwork…" : string.Empty;
    public string ArtworkPrompt { get => _artworkPrompt; set { if (_artworkPrompt == value) return; _artworkPrompt = value ?? string.Empty; OnPropertyChanged(); OnPropertyChanged(nameof(CanResetArtworkPrompt)); OnPropertyChanged(nameof(HasCustomArtworkPrompt)); ResetArtworkPromptCommand.NotifyCanExecuteChanged(); } }
    public string ArtworkAdjustmentPrompt
    {
        get => _artworkAdjustmentPrompt;
        set
        {
            if (_artworkAdjustmentPrompt == value) return;
            _artworkAdjustmentPrompt = value ?? string.Empty;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanAdjustExistingArtwork));
            OnPropertyChanged(nameof(ArtworkAdjustmentAvailabilityMessage));
            OnPropertyChanged(nameof(HasCurrentArtwork));
            AdjustExistingArtworkCommand.NotifyCanExecuteChanged();
        }
    }
    public ArtworkContrast ArtworkContrast
    {
        get => _artworkContrast;
        set
        {
            if (_artworkContrast == value) return;
            _artworkContrast = value;
            OnPropertyChanged();
            if (!_isApplyingState)
                _ = PersistArtworkPromptPreferencesAsync(preserveCustomPrompt: true);
        }
    }
    public bool IncludeSllCompositionGuidance
    {
        get => _includeSllCompositionGuidance;
        set
        {
            if (_includeSllCompositionGuidance == value) return;
            _includeSllCompositionGuidance = value;
            OnPropertyChanged();
            if (!_isApplyingState)
                _ = PersistArtworkPromptPreferencesAsync(preserveCustomPrompt: true);
        }
    }
    public static IReadOnlyList<ArtworkContrastChoice> ArtworkContrastOptions { get; } =
    [
        new(ArtworkContrast.LightOnDark, "Light on dark"),
        new(ArtworkContrast.DarkOnLight, "Dark on light")
    ];
    public bool CanResetArtworkPrompt => !IsReadOnly && !IsArtworkBusy && HasCustomArtworkPrompt;
    public bool HasCustomArtworkPrompt => !string.IsNullOrWhiteSpace(_artworkPromptOverride)
        || !string.IsNullOrWhiteSpace(_artworkPrompt) && !string.Equals(_artworkPrompt, _defaultArtworkPrompt, StringComparison.Ordinal);
    public RelayCommand GenerateArtworkCommand { get; }
    public RelayCommand AdjustExistingArtworkCommand { get; }
    public RelayCommand ResetArtworkPromptCommand { get; }
    public RelayCommand CancelArtworkCommand { get; }
    public RelayCommand ConfirmListingMigrationCommand { get; }
    public RelayCommand CancelListingMigrationCommand { get; }
    public RelayCommand AddArtworkVariantCommand { get; }

    // --- Commands ---
    public async Task SelectConfigurationAsync(Guid offeringId, CancellationToken ct = default)
    {
        if (IsBusy || IsReadOnly) return;
        IsBusy = true;
        try
        {
            var result = await _designStageService.SelectConfigurationAsync(_itemId, offeringId, ct).ConfigureAwait(true);
            ErrorMessage = result.Error;
            if (result.MigrationPreview is not null)
            {
                _pendingListingMigration = result.MigrationPreview;
                OnPropertyChanged(nameof(IsListingMigrationReviewVisible));
                OnPropertyChanged(nameof(ListingMigrationReviewSummary));
                ConfirmListingMigrationCommand.NotifyCanExecuteChanged();
                CancelListingMigrationCommand.NotifyCanExecuteChanged();
            }
            if (result.Succeeded)
            {
                await LoadAsync(_itemId, !IsReadOnly, ct).ConfigureAwait(true);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task ConfirmListingMigrationAsync(CancellationToken cancellationToken = default)
    {
        if (_pendingListingMigration is not { } migration || IsBusy) return;
        IsBusy = true;
        try
        {
            var result = await _designStageService.ConfirmOfferingMigrationAsync(migration, cancellationToken).ConfigureAwait(true);
            _pendingListingMigration = null;
            OnPropertyChanged(nameof(IsListingMigrationReviewVisible));
            OnPropertyChanged(nameof(ListingMigrationReviewSummary));
            ConfirmListingMigrationCommand.NotifyCanExecuteChanged();
            CancelListingMigrationCommand.NotifyCanExecuteChanged();
            ErrorMessage = result.Error;
            await LoadAsync(_itemId, _canEditContext, cancellationToken).ConfigureAwait(true);
        }
        finally { IsBusy = false; }
    }

    public async Task CancelListingMigrationAsync(CancellationToken cancellationToken = default)
    {
        if (_pendingListingMigration is null) return;
        _pendingListingMigration = null;
        OnPropertyChanged(nameof(IsListingMigrationReviewVisible));
        OnPropertyChanged(nameof(ListingMigrationReviewSummary));
        ConfirmListingMigrationCommand.NotifyCanExecuteChanged();
        CancelListingMigrationCommand.NotifyCanExecuteChanged();
        await LoadAsync(_itemId, _canEditContext, cancellationToken).ConfigureAwait(true);
    }

    public void RequestStaleConfigurationRecovery(FulfillmentOffering offering)
    {
        if (!CanRecoverStaleConfiguration || IsBusy)
        {
            return;
        }

        _pendingRecoveryOffering = offering;
        RecoveryConfirmationMessage =
            $"Replace '{StaleConfigurationDisplayName ?? "the unavailable configuration"}' with '{offering.Name}'? " +
            "Selected colors, design rows, slot assignments, and artwork target settings will be cleared. " +
            "Concept/SLL, managed files, Supporting Images, and Listing data will remain, but prior outputs are not validated for the replacement.";
        IsRecoveryConfirmationVisible = true;
    }

    public async Task ConfirmStaleConfigurationRecoveryAsync(CancellationToken cancellationToken = default)
    {
        if (_pendingRecoveryOffering is null || !CanRecoverStaleConfiguration || IsBusy)
        {
            return;
        }

        var replacementOfferingId = _pendingRecoveryOffering.Id;
        IsBusy = true;
        try
        {
            var result = await _designStageService.RecoverStaleConfigurationAsync(
                _itemId, replacementOfferingId, cancellationToken).ConfigureAwait(true);
            var recoveryError = result.Error;
            ClearPendingRecovery();
            await LoadAsync(_itemId, _canEditContext, cancellationToken).ConfigureAwait(true);
            ErrorMessage = recoveryError;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            var recoveryError = $"The listing configuration could not be recovered. {exception.Message}";
            ClearPendingRecovery();
            await LoadAsync(_itemId, _canEditContext, cancellationToken).ConfigureAwait(true);
            ErrorMessage = recoveryError;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void CancelStaleConfigurationRecovery()
    {
        ClearPendingRecovery();
    }

    private async Task PersistSelectedOfferingAsync(Guid offeringId)
    {
        try
        {
            await SelectConfigurationAsync(offeringId).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ErrorMessage = $"The listing configuration could not be persisted. {ex.Message}";
        }
    }

    private async Task PersistArtworkPreferencesAsync()
    {
        if (_isApplyingState || _itemId == Guid.Empty || IsReadOnly)
        {
            return;
        }

        try
        {
            await _artworkPreferenceSaveGate.WaitAsync().ConfigureAwait(true);
            try
            {
                var result = await _designStageService.SaveArtworkPreferencesAsync(
                    _itemId, _selectedArtworkTargetId, _transparentBackground).ConfigureAwait(true);
                if (!result.Succeeded && !string.IsNullOrWhiteSpace(result.Error))
                {
                    ErrorMessage = result.Error;
                }
                else if (result.State is { } state && _artworkPromptOverride is null)
                {
                    _defaultArtworkPrompt = state.DefaultArtworkPrompt;
                    ArtworkPrompt = _defaultArtworkPrompt ?? string.Empty;
                }
            }
            finally
            {
                _artworkPreferenceSaveGate.Release();
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ErrorMessage = $"The artwork preferences could not be persisted. {exception.Message}";
        }
    }

    public async Task SaveArtworkPromptAsync(CancellationToken cancellationToken = default)
    {
        await PersistArtworkPromptPreferencesAsync(preserveCustomPrompt: true, cancellationToken).ConfigureAwait(true);
    }

    public async Task ResetArtworkPromptAsync(CancellationToken cancellationToken = default)
    {
        if (_isDisposed || IsReadOnly || IsArtworkBusy || _itemId == Guid.Empty)
        {
            return;
        }

        await SavePromptPreferencesCoreAsync(null, ArtworkContrast, IncludeSllCompositionGuidance, cancellationToken).ConfigureAwait(true);
    }

    private async Task<bool> PersistArtworkPromptPreferencesAsync(
        bool preserveCustomPrompt,
        CancellationToken cancellationToken = default)
    {
        if (_isApplyingState || _itemId == Guid.Empty || IsReadOnly)
        {
            return false;
        }

        var promptOverride = preserveCustomPrompt
            && !string.IsNullOrWhiteSpace(_artworkPrompt)
            && !string.Equals(_artworkPrompt, _defaultArtworkPrompt, StringComparison.Ordinal)
                ? _artworkPrompt
                : null;
        return await SavePromptPreferencesCoreAsync(promptOverride, ArtworkContrast, IncludeSllCompositionGuidance, cancellationToken).ConfigureAwait(true);
    }

    private async Task<bool> SavePromptPreferencesCoreAsync(
        string? promptOverride,
        ArtworkContrast contrast,
        bool includeSllCompositionGuidance,
        CancellationToken cancellationToken)
    {
        try
        {
            await _artworkPreferenceSaveGate.WaitAsync(cancellationToken).ConfigureAwait(true);
            try
            {
                var result = await _designStageService.SaveArtworkPromptPreferencesAsync(
                    _itemId, promptOverride, ArtworkAdjustmentPrompt, contrast, includeSllCompositionGuidance, cancellationToken).ConfigureAwait(true);
                if (!result.Succeeded)
                {
                    ErrorMessage = result.Error;
                    return false;
                }

                if (result.State is { } state)
                {
                    _isApplyingState = true;
                    try
                    {
                        _defaultArtworkPrompt = state.DefaultArtworkPrompt;
                        _artworkPromptOverride = state.ArtworkPromptOverride;
                        _artworkPrompt = state.ArtworkPromptOverride ?? state.DefaultArtworkPrompt ?? string.Empty;
                        _artworkAdjustmentPrompt = state.ArtworkAdjustmentPrompt ?? string.Empty;
                        _artworkContrast = state.ArtworkContrast;
                        _includeSllCompositionGuidance = state.IncludeSllCompositionGuidance;
                        OnPropertyChanged(nameof(ArtworkPrompt));
                        OnPropertyChanged(nameof(ArtworkAdjustmentPrompt));
                        OnPropertyChanged(nameof(ArtworkContrast));
                        OnPropertyChanged(nameof(IncludeSllCompositionGuidance));
                        OnPropertyChanged(nameof(CanResetArtworkPrompt));
                    }
                    finally
                    {
                        _isApplyingState = false;
                    }
                }

                ResetArtworkPromptCommand.NotifyCanExecuteChanged();
                return true;
            }
            finally
            {
                _artworkPreferenceSaveGate.Release();
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ErrorMessage = $"The artwork prompt could not be persisted. {exception.Message}";
            return false;
        }
    }

    private DesignSlotViewModel? CurrentDefaultArtworkSlot() =>
        Rows.SingleOrDefault(row => row.IsDefault)?.Slots.SingleOrDefault(slot => slot.DesignAreaId == _selectedArtworkTargetId);

    public async Task ToggleColorAsync(string colorValue, bool add, CancellationToken ct = default)
    {
        if (IsBusy || IsReadOnly) return;
        IsBusy = true;
        try
        {
            DesignStageResult result;
            if (add)
            {
                result = await _designStageService.AddSelectedColorAsync(_itemId, colorValue, ct).ConfigureAwait(true);
            }
            else
            {
                result = await _designStageService.RemoveSelectedColorAsync(_itemId, colorValue, ct).ConfigureAwait(true);
            }
            ErrorMessage = result.Error;
            if (result.Succeeded)
            {
                await LoadAsync(_itemId, !IsReadOnly, ct).ConfigureAwait(true);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task MakeSpecificForColorAsync(string colorValue, CancellationToken ct = default)
    {
        if (IsBusy || IsReadOnly) return;
        IsBusy = true;
        try
        {
            var result = await _designStageService.MakeSpecificForColorAsync(_itemId, colorValue, ct).ConfigureAwait(true);
            ErrorMessage = result.Error;
            if (result.Succeeded)
            {
                await LoadAsync(_itemId, !IsReadOnly, ct).ConfigureAwait(true);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task AddArtworkVariantAsync(CancellationToken ct = default)
    {
        if (!HasConfiguration || IsReadOnly || IsBusy) return;
        IsBusy = true;
        try
        {
            var result = await _designStageService.AddArtworkVariantAsync(_itemId, cancellationToken: ct).ConfigureAwait(true);
            if (!result.Succeeded)
            {
                ErrorMessage = result.Error;
                return;
            }

            await LoadAsync(_itemId, !IsReadOnly, ct).ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
            AddArtworkVariantCommand.NotifyCanExecuteChanged();
        }
    }

    public async Task RemoveSpecificRowAsync(Guid rowId, CancellationToken ct = default)
    {
        if (IsBusy || IsReadOnly) return;
        IsBusy = true;
        try
        {
            var result = await _designStageService.RemoveSpecificRowAsync(_itemId, rowId, ct).ConfigureAwait(true);
            ErrorMessage = result.Error;
            if (result.Succeeded)
            {
                await LoadAsync(_itemId, !IsReadOnly, ct).ConfigureAwait(true);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task AssignSlotImageAsync(Guid rowId, Guid designAreaId, string sourcePath, CancellationToken ct = default)
    {
        if (IsBusy || IsReadOnly) return;
        IsBusy = true;
        try
        {
            var result = await _designStageService.AssignSlotImageAsync(_itemId, rowId, designAreaId, sourcePath, ct).ConfigureAwait(true);
            ErrorMessage = result.Error;
            if (result.Succeeded)
            {
                await LoadAsync(_itemId, !IsReadOnly, ct).ConfigureAwait(true);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RemoveSlotImageAsync(Guid rowId, Guid designAreaId, CancellationToken ct = default)
    {
        if (IsBusy || IsReadOnly) return;
        IsBusy = true;
        try
        {
            var result = await _designStageService.RemoveSlotImageAsync(_itemId, rowId, designAreaId, ct).ConfigureAwait(true);
            ErrorMessage = result.Error;
            if (result.Succeeded)
            {
                await LoadAsync(_itemId, !IsReadOnly, ct).ConfigureAwait(true);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task PreviewSlotImageAsync(Guid rowId, Guid designAreaId, CancellationToken ct = default)
    {
        if (IsBusy || _isDisposed) return;
        IsBusy = true;
        try
        {
            var result = await _designStageService.InspectSlotArtworkAsync(_itemId, rowId, designAreaId, ct).ConfigureAwait(true);
            if (_isDisposed) return;
            if (!result.Succeeded || result.Png is null || result.Inspection is null)
            {
                if (string.Equals(result.Error, "Artwork adjustment is unavailable.", StringComparison.Ordinal)
                    || string.Equals(result.Error, "Only final Design PNG artwork can be adjusted.", StringComparison.Ordinal))
                {
                    await using var legacyPreview = await _designStageService.OpenSlotPreviewAsync(rowId, designAreaId, ct).ConfigureAwait(true);
                    using var buffer = new MemoryStream();
                    await legacyPreview.CopyToAsync(buffer, ct).ConfigureAwait(true);
                    if (_isDisposed) return;
                    SetPreviewImage(buffer.ToArray());
                    PreviewAssetId = Guid.Empty;
                    _previewRowId = Guid.Empty;
                    _previewDesignAreaId = Guid.Empty;
                    _isFinalArtworkPreview = false;
                    _artworkInspection = null;
                    _draftArtworkBounds = null;
                    _isArtworkAdjustmentMode = false;
                    _isArtworkAdjustmentDirty = false;
                    ErrorMessage = null;
                    PreviewStatusMessage = string.Equals(result.Error, "Only final Design PNG artwork can be adjusted.", StringComparison.Ordinal)
                        ? "This artwork can be previewed, but adjustment requires final Design PNG artwork."
                        : "Artwork adjustment is unavailable for this preview.";
                    NotifyArtworkPreviewState();
                    ShowPreviewDialog = true;
                    return;
                }

                ErrorMessage = result.Error ?? "The managed artwork could not be opened.";
                return;
            }

            SetPreviewImage(result.Png);
            PreviewAssetId = result.AssetId;
            _previewRowId = rowId;
            _previewDesignAreaId = designAreaId;
            _isFinalArtworkPreview = true;
            _artworkInspection = result.Inspection;
            _draftArtworkBounds = result.Inspection.VisibleBounds;
            _isArtworkAdjustmentMode = false;
            _isArtworkAdjustmentDirty = false;
            PreviewStatusMessage = result.Inspection.HasVisibleArtwork ? string.Empty : "No visible artwork was found in this image.";
            NotifyArtworkPreviewState();
            ShowPreviewDialog = true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ErrorMessage = $"Preview failed: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task ExportSlotImageAsync(Guid rowId, Guid designAreaId, string destinationPath, CancellationToken ct = default)
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            await _designStageService.ExportSlotImageAsync(rowId, designAreaId, destinationPath, ct).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ErrorMessage = $"Export failed: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task ExportSupportingImageAsync(Guid assetId, string destinationPath, CancellationToken ct = default)
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            await _designStageService.ExportSupportingImageAsync(assetId, destinationPath, ct).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ErrorMessage = $"Export failed: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task ImportSupportingImageAsync(string sourcePath, CancellationToken ct = default)
    {
        if (IsBusy || IsReadOnly) return;
        IsBusy = true;
        try
        {
            var result = await _designStageService.ImportSupportingImageAsync(_itemId, sourcePath, ct).ConfigureAwait(true);
            ErrorMessage = result.Error;
            if (result.Succeeded)
            {
                await LoadAsync(_itemId, !IsReadOnly, ct).ConfigureAwait(true);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void PreviewSupportingImage(Guid assetId, string? thumbnailPath)
    {
        if (_isDisposed)
        {
            return;
        }

        // For supporting images, load the thumbnail directly from the managed file path
        try
        {
            _isFinalArtworkPreview = false;
            _artworkInspection = null;
            _draftArtworkBounds = null;
            _isArtworkAdjustmentMode = false;
            _isArtworkAdjustmentDirty = false;
            PreviewStatusMessage = string.Empty;
            NotifyArtworkPreviewState();
            PreviewStream?.Dispose();
            PreviewBitmap?.Dispose();
            PreviewStream = null;

            if (thumbnailPath is not null && File.Exists(thumbnailPath))
            {
                PreviewBitmap = new Bitmap(thumbnailPath);
            }
            else
            {
                PreviewBitmap = null;
                ErrorMessage = "Could not open supporting image preview (file not found).";
            }

            PreviewAssetId = assetId;
            ShowPreviewDialog = true;
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Preview failed: {ex.Message}";
        }
    }

    public async Task RemoveSupportingImageAsync(Guid assetId, CancellationToken ct = default)
    {
        if (IsBusy || IsReadOnly) return;
        IsBusy = true;
        try
        {
            var result = await _designStageService.RemoveSupportingImageAsync(_itemId, assetId, ct).ConfigureAwait(true);
            ErrorMessage = result.Error;
            if (result.Succeeded)
            {
                await LoadAsync(_itemId, !IsReadOnly, ct).ConfigureAwait(true);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void ClosePreviewDialog()
    {
        ShowPreviewDialog = false;
        PreviewBitmap?.Dispose();
        PreviewBitmap = null;
        PreviewStream?.Dispose();
        PreviewStream = null;
        _previewRowId = Guid.Empty;
        _previewDesignAreaId = Guid.Empty;
        _isFinalArtworkPreview = false;
        _artworkInspection = null;
        _draftArtworkBounds = null;
        _isArtworkAdjustmentMode = false;
        _isArtworkAdjustmentDirty = false;
        PreviewStatusMessage = string.Empty;
        NotifyArtworkPreviewState();
    }

    public void BeginArtworkAdjustment()
    {
        if (!CanBeginArtworkAdjustment || _artworkInspection?.VisibleBounds is not ArtworkPixelRectangle bounds) return;
        _isArtworkAdjustmentMode = true;
        _draftArtworkBounds = bounds;
        _isArtworkAdjustmentDirty = false;
        PreviewStatusMessage = "Drag the artwork to move it. Drag the lower-right handle to resize proportionally.";
        NotifyArtworkPreviewState();
    }

    public void UpdateArtworkAdjustmentBounds(ArtworkPixelRectangle bounds)
    {
        if (!IsArtworkAdjustmentMode || !bounds.IsFinitePositive) return;
        _draftArtworkBounds = bounds;
        _isArtworkAdjustmentDirty = _artworkInspection?.VisibleBounds is not ArtworkPixelRectangle original || original != bounds;
        OnPropertyChanged(nameof(DraftArtworkBounds));
        OnPropertyChanged(nameof(IsArtworkAdjustmentDirty));
        NotifyArtworkPreviewState();
    }

    public void CancelArtworkAdjustment()
    {
        if (!IsArtworkAdjustmentMode || IsBusy) return;
        _draftArtworkBounds = _artworkInspection?.VisibleBounds;
        _isArtworkAdjustmentMode = false;
        _isArtworkAdjustmentDirty = false;
        PreviewStatusMessage = string.Empty;
        OnPropertyChanged(nameof(DraftArtworkBounds));
        NotifyArtworkPreviewState();
    }

    public async Task ApplyArtworkAdjustmentAsync(CancellationToken cancellationToken = default)
    {
        if (!CanApplyArtworkAdjustment || _draftArtworkBounds is not ArtworkPixelRectangle bounds) return;
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var result = await _designStageService.ApplySlotArtworkAdjustmentAsync(
                _itemId,
                _previewRowId,
                _previewDesignAreaId,
                bounds,
                cancellationToken).ConfigureAwait(true);
            if (!result.Succeeded)
            {
                ErrorMessage = result.Error ?? "The artwork adjustment could not be applied.";
                return;
            }

            _isArtworkAdjustmentMode = false;
            _isArtworkAdjustmentDirty = false;
            await LoadAsync(_itemId, !IsReadOnly, cancellationToken).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ErrorMessage = $"The artwork adjustment could not be applied. {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }

        if (ErrorMessage is null && _isFinalArtworkPreview)
            await PreviewSlotImageAsync(_previewRowId, _previewDesignAreaId, cancellationToken).ConfigureAwait(true);
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        Interlocked.Increment(ref _loadGeneration);
        Interlocked.Increment(ref _artworkAvailabilityGeneration);
        InvalidateArtworkOperation();
        ClosePreviewDialog();
        CloseColorRemovalDialog();

        foreach (var row in Rows)
        {
            foreach (var slot in row.Slots)
            {
                slot.Dispose();
            }
        }

        Rows.Clear();
        foreach (var image in SupportingImages)
        {
            image.Dispose();
        }

        SupportingImages.Clear();
    }

    private async void OnColorRemovalApplied(object? sender, GlobalColorRemovalApplyResult result)
    {
        if (!result.Succeeded || _isDisposed)
        {
            return;
        }

        ErrorMessage = null;
        try
        {
            await LoadAsync(_itemId, _canEditContext).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            ErrorMessage = "The transparent image was created, but the Design view refresh was interrupted. Reopen the Item to see it.";
        }
    }

    public async Task GenerateArtworkAsync(CancellationToken cancellationToken = default, bool editExistingArtwork = false)
    {
        if (_isDisposed || (editExistingArtwork ? !CanAdjustExistingArtwork : !CanGenerateArtwork)
            || _aiConfiguration is null || _selectedArtworkTargetId is not Guid targetId)
            return;

        var operationGeneration = Volatile.Read(ref _artworkOperationGeneration);
        var operationItemId = _itemId;
        var operationCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _artworkCts?.Cancel();
        _artworkCts?.Dispose();
        _artworkCts = operationCts;
        IsArtworkBusy = true;
        ErrorMessage = null;
        try
        {
            if (!await PersistArtworkPromptPreferencesAsync(preserveCustomPrompt: true).ConfigureAwait(true))
            {
                return;
            }
            var key = await _aiConfiguration.ReadApiKeyAsync(operationCts.Token).ConfigureAwait(true);
            var profile = _aiConfiguration.Current.Artwork;
            var endpoints = await _aiConfiguration.GetArtworkEndpointsAsync(operationCts.Token).ConfigureAwait(true);
            ApplyArtworkEndpointCapabilities(endpoints);
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(profile.ModelId))
            {
                ErrorMessage = "Configure an Artwork image model and API key in AI Settings.";
                return;
            }
            if (!HasCompatibleArtworkEndpoint(transparentBackground: false))
            {
                ErrorMessage = _artworkCapabilityMessage ?? "The selected image model has no endpoint compatible with this target and privacy policy.";
                return;
            }

            var result = await _artworkGenerationService!.GenerateAsync(new ArtworkGenerationRequest(
                _itemId, targetId, key, profile, _aiConfiguration.AvailableModels, endpoints,
                TransparentBackground, _aiConfiguration.Current.RequireZeroDataRetention,
                ArtworkPrompt, ArtworkContrast, editExistingArtwork, ArtworkAdjustmentPrompt), operationCts.Token).ConfigureAwait(true);
            if (!IsCurrentArtworkOperation(operationGeneration, operationItemId, targetId, operationCts.Token))
            {
                return;
            }

            ErrorMessage = result.Error;
            if (result.Succeeded)
            {
                try
                {
                    // LoadAsync invalidates the completed operation before refreshing the view.
                    await LoadAsync(operationItemId, _canEditContext, cancellationToken).ConfigureAwait(true);
                }
                catch (OperationCanceledException)
                {
                    ErrorMessage = "Artwork was generated and saved, but the Design view refresh was interrupted. Reopen the Item to see it.";
                }
            }
        }
        catch (OperationCanceledException)
        {
            if (IsCurrentArtworkOperation(operationGeneration, operationItemId, targetId, operationCts.Token))
            {
                ErrorMessage = "Artwork generation cancelled. A dispatched provider request may still incur cost.";
            }
        }
        catch (Exception exception)
        {
            if (IsCurrentArtworkOperation(operationGeneration, operationItemId, targetId, operationCts.Token))
            {
                ErrorMessage = exception.Message;
            }
        }
        finally
        {
            IsArtworkBusy = false;
            if (ReferenceEquals(_artworkCts, operationCts))
            {
                _artworkCts = null;
                operationCts.Dispose();
            }
        }
    }

    // --- Load ---
    public async Task LoadAsync(Guid itemId, bool canEdit, CancellationToken cancellationToken = default)
    {
        if (_isDisposed)
        {
            return;
        }

        InvalidateArtworkOperation();
        var loadGeneration = Interlocked.Increment(ref _loadGeneration);
        _artworkCapabilitiesLoaded = false;
        _artworkEndpoints = [];
        _artworkCapabilityMessage = null;
        NotifyArtworkCapabilityState();
        _canEditContext = canEdit;
        ClearPendingRecovery();
        ErrorMessage = null;
        IsReadOnly = !canEdit;
        ReadOnlyReason = canEdit ? string.Empty : "Design stage content is read-only while the item is protected or an earlier stage is being reviewed.";
        _itemId = itemId;
        ClearLoadedStateForReload();

        // A target change persists asynchronously from the selection setter. Serialize a
        // subsequent stage load behind that save so immediate navigation cannot reload
        // the previous preference and overwrite the in-memory selection.
        DesignStageState state;
        await _artworkPreferenceSaveGate.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            state = await _designStageService.LoadDesignStageStateAsync(itemId, cancellationToken).ConfigureAwait(true);
        }
        finally
        {
            _artworkPreferenceSaveGate.Release();
        }
        if (_isDisposed || loadGeneration != Volatile.Read(ref _loadGeneration))
        {
            return;
        }

        _isApplyingState = true;
        try
        {
            HasStaleConfiguration = state.HasStaleConfiguration;
            _offeringReadiness = state.SelectedOfferingReadiness;
            OnPropertyChanged(nameof(OfferingReadinessSummary));
            OnPropertyChanged(nameof(ReadyMockupTemplateCount));
            OnPropertyChanged(nameof(OfferingReadinessGuidance));
            OnPropertyChanged(nameof(HasOfferingReadinessGuidance));
            OnPropertyChanged(nameof(HasOfferingReadiness));
            _isDesignTriangleComplete = state.IsDesignTriangleComplete;
            _hasDefaultRowWithSelectedColor = state.HasDefaultRowWithSelectedColor;
            CanRecoverStaleConfiguration = canEdit && state.CanRecoverStaleConfiguration;
            StaleConfigurationDisplayName = state.StaleConfigurationDisplayName;
            RecoveryGuidance = state.RecoveryGuidance;
            HasConfiguration = state.SelectedOfferingId is not null;
            SelectedOfferingId = state.SelectedOfferingId;
            SelectedOfferingName = state.SelectedOfferingName;
            SelectedBlueprintName = state.SelectedBlueprintName;
            ProviderNetworkWarning = state.ProviderNetworkWarning;
            ArtworkTargets.Clear();
            RefreshArtworkStyles(state);
            SelectedArtworkStyle = GetArtworkStyleOption(state);
            OnPropertyChanged(nameof(ArtworkStyleGuidance));
            OnPropertyChanged(nameof(ArtworkGenerationGuidance));
            var selectedBlueprint = state.SelectedOfferingId is Guid offeringId
                ? state.AvailableBlueprintOfferings.FirstOrDefault(value => value.Id == offeringId)
                : null;
            foreach (var placeholder in state.AvailablePlaceholders)
            {
                var recommendsTransparency = string.Equals(placeholder.ArtworkGuidance?.Background, "transparent", StringComparison.OrdinalIgnoreCase);
                ArtworkTargets.Add(new ArtworkTargetOption(placeholder.Id, placeholder.Name,
                    $"{placeholder.Position} · {placeholder.Width}×{placeholder.Height}px", selectedBlueprint?.PrimaryArtworkDesignAreaId == placeholder.Id, recommendsTransparency,
                    placeholder.Width, placeholder.Height));
            }

            var defaultTargetId = selectedBlueprint?.PrimaryArtworkDesignAreaId is Guid primary && ArtworkTargets.Any(value => value.Id == primary)
                ? primary
                : (Guid?)null;
            SelectedArtworkTargetId = state.HasPersistedArtworkTargetPreference
                ? state.PersistedArtworkTargetId
                : defaultTargetId;
            _defaultArtworkPrompt = state.DefaultArtworkPrompt;
            _artworkPromptOverride = state.ArtworkPromptOverride;
            _artworkPrompt = state.ArtworkPromptOverride ?? state.DefaultArtworkPrompt ?? string.Empty;
            _artworkAdjustmentPrompt = state.ArtworkAdjustmentPrompt ?? string.Empty;
            _artworkContrast = state.ArtworkContrast;
            _includeSllCompositionGuidance = state.IncludeSllCompositionGuidance;
            _listingPreviewColors = state.ListingPreviewColors;
            OnPropertyChanged(nameof(ArtworkPrompt));
            OnPropertyChanged(nameof(ArtworkAdjustmentPrompt));
            OnPropertyChanged(nameof(ArtworkContrast));
            OnPropertyChanged(nameof(IncludeSllCompositionGuidance));
            OnPropertyChanged(nameof(CanResetArtworkPrompt));
            OnPropertyChanged(nameof(CanAdjustExistingArtwork));
            OnPropertyChanged(nameof(HasCurrentArtwork));
            TransparentBackground = state.PersistedTransparentBackground
                ?? ArtworkTargets.SingleOrDefault(value => value.Id == SelectedArtworkTargetId)?.RecommendsTransparency
                ?? false;

            var selectedOffering = state.SelectedOfferingId is not null
                ? state.AvailableOfferings.SingleOrDefault(o => o.Id == state.SelectedOfferingId.Value)
                : null;
            if (state.IsReadOnly)
            {
                IsReadOnly = true;
                ReadOnlyReason = state.ReadOnlyReason;
            }

            // Available offerings
            AvailableOfferings.Clear();
            foreach (var offering in state.AvailableOfferings)
            {
                AvailableOfferings.Add(offering);
            }

            RecoveryOfferings.Clear();
            foreach (var offering in state.RecoveryOfferings)
            {
                RecoveryOfferings.Add(offering);
            }

            // Reapply the selected item after rebuilding the source collection. Avalonia
            // may clear SelectedItem while the old collection is being replaced; that
            // binding update must not be treated as a user selection to persist.
            _selectedOffering = selectedOffering;
            OnPropertyChanged(nameof(SelectedOffering));

            // Ensure SelectedOfferingStatus is re-evaluated now that offerings are populated
            OnPropertyChanged(nameof(SelectedOfferingStatus));

            // Available colors
            AvailableColors.Clear();
            foreach (var color in state.AvailableColors)
            {
                var isSelected = state.SelectedColors.Any(c => string.Equals(c, color, StringComparison.OrdinalIgnoreCase));
                AvailableColors.Add(new DesignColorViewModel(color, isSelected, IsReadOnly));
            }

            // Selected colors
            SelectedColors.Clear();
            foreach (var color in state.SelectedColors)
            {
                SelectedColors.Add(new DesignColorViewModel(color, true, IsReadOnly));
            }

            // Rows — dispose old slot bitmaps first
            foreach (var row in Rows)
            {
                foreach (var slot in row.Slots)
                {
                    slot.Dispose();
                }
            }
            Rows.Clear();
            foreach (var row in state.Rows)
            {
                Rows.Add(new DesignRowViewModel(row, IsReadOnly));
            }

            // Supporting images — dispose old slot bitmaps first
            foreach (var img in SupportingImages)
            {
                img.Dispose();
            }
            SupportingImages.Clear();
            foreach (var img in state.SupportingImages)
            {
                var viewModel = new DesignSlotViewModel(img, IsReadOnly);
                PrepareColorRemovalAvailability(viewModel);
                SupportingImages.Add(viewModel);
            }

            foreach (var row in Rows)
            {
                foreach (var slot in row.Slots)
                {
                    PrepareColorRemovalAvailability(slot);
                }
            }
            OnPropertyChanged(nameof(CanAdjustExistingArtwork));
        }
        finally
        {
            _isApplyingState = false;
        }

        await RefreshColorRemovalAvailabilityAsync(loadGeneration, cancellationToken).ConfigureAwait(true);
        await RefreshArtworkAvailabilityAsync(cancellationToken).ConfigureAwait(true);
    }

    private void PrepareColorRemovalAvailability(DesignSlotViewModel slot)
    {
        if (_globalColorRemovalService is null)
        {
            return;
        }

        slot.SetColorRemovalAvailability(
            false,
            slot.HasImage
                ? "Checking whether this image is a supported readable raster..."
                : "Global color removal requires an image.");
    }

    private async Task RefreshColorRemovalAvailabilityAsync(long loadGeneration, CancellationToken cancellationToken)
    {
        if (_globalColorRemovalService is null)
        {
            return;
        }

        var slots = Rows.SelectMany(row => row.Slots)
            .Concat(SupportingImages)
            .Where(slot => slot.AssetId is not null)
            .ToArray();
        foreach (var slot in slots)
        {
            if (_isDisposed || loadGeneration != Volatile.Read(ref _loadGeneration))
            {
                return;
            }

            var result = await _globalColorRemovalService.CheckAvailabilityAsync(
                _itemId,
                slot.AssetId!.Value,
                cancellationToken).ConfigureAwait(true);
            if (_isDisposed || loadGeneration != Volatile.Read(ref _loadGeneration))
            {
                return;
            }

            slot.SetColorRemovalAvailability(result.Available, result.Reason);
        }
    }

    private void ClearLoadedStateForReload()
    {
        _isApplyingState = true;
        try
        {
            HasConfiguration = false;
            HasStaleConfiguration = false;
            CanRecoverStaleConfiguration = false;
            StaleConfigurationDisplayName = null;
            RecoveryGuidance = string.Empty;
            SelectedOfferingId = null;
            SelectedOfferingName = null;
            SelectedBlueprintName = null;
            ProviderNetworkWarning = null;
            _selectedOffering = null;
            OnPropertyChanged(nameof(SelectedOffering));
            SelectedRecoveryOffering = null;
            SelectedArtworkTargetId = null;
            _selectedArtworkStyle = ArtworkStyleOption.General;
            OnPropertyChanged(nameof(SelectedArtworkStyle));
            ArtworkStyles.Clear();
            ArtworkStyles.Add(ArtworkStyleOption.General);
            TransparentBackground = false;

            ArtworkTargets.Clear();
            AvailableOfferings.Clear();
            RecoveryOfferings.Clear();
            AvailableColors.Clear();
            SelectedColors.Clear();

            foreach (var row in Rows)
            {
                foreach (var slot in row.Slots)
                {
                    slot.Dispose();
                }
            }
            Rows.Clear();

            foreach (var image in SupportingImages)
            {
                image.Dispose();
            }
            SupportingImages.Clear();
        }
        finally
        {
            _isApplyingState = false;
        }
    }

    public async Task RefreshArtworkAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        var generation = Interlocked.Increment(ref _artworkAvailabilityGeneration);
        if (_aiConfiguration is null || _itemId == Guid.Empty)
        {
            ApplyArtworkEndpointCapabilities([], "Configure an Artwork image model and API key in AI Settings.");
            return;
        }

        try
        {
            var endpoints = await _aiConfiguration.GetArtworkEndpointsAsync(cancellationToken).ConfigureAwait(true);
            if (generation != Volatile.Read(ref _artworkAvailabilityGeneration)) return;
            ApplyArtworkEndpointCapabilities(endpoints);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            if (generation != Volatile.Read(ref _artworkAvailabilityGeneration)) return;
            ApplyArtworkEndpointCapabilities([], "Image endpoint capabilities could not be loaded. Review Artwork AI Settings and try again.");
        }
    }

    private void ApplyArtworkEndpointCapabilities(
        IReadOnlyList<AiImageEndpointCapabilities> endpoints,
        string? unavailableMessage = null)
    {
        _artworkEndpoints = endpoints;
        _artworkCapabilitiesLoaded = true;
        _artworkCapabilityMessage = unavailableMessage;
        if (_transparentBackground && !HasCompatibleArtworkEndpoint(transparentBackground: true))
        {
            _transparentBackground = false;
            OnPropertyChanged(nameof(TransparentBackground));
        }
        NotifyArtworkCapabilityState();
    }

    private bool HasCompatibleArtworkEndpoint(bool transparentBackground, bool requireInputReference = false)
    {
        if (!_artworkCapabilitiesLoaded || _aiConfiguration?.Current.Artwork.ModelId is not { Length: > 0 } modelId)
            return false;
        var target = ArtworkTargets.SingleOrDefault(candidate => candidate.Id == _selectedArtworkTargetId);
        return target is not null && AiImageEndpointPolicy.SelectEndpoint(
            _artworkEndpoints,
            modelId,
            _aiConfiguration.Current.RequireZeroDataRetention,
            transparentBackground,
            new AiImageSize(target.Width, target.Height),
            requireInputReference) is not null;
    }

    private bool HasCompatibleStyleEndpoint(int referenceCount)
    {
        if (!_artworkCapabilitiesLoaded || _aiConfiguration?.Current.Artwork.ModelId is not { Length: > 0 } modelId) return false;
        var target = ArtworkTargets.SingleOrDefault(candidate => candidate.Id == _selectedArtworkTargetId);
        return target is not null && AiImageEndpointPolicy.SelectEndpoint(
            _artworkEndpoints.Where(endpoint => (endpoint.Parameters?.MaxInputReferences ?? 0) >= referenceCount).ToArray(),
            modelId,
            _aiConfiguration.Current.RequireZeroDataRetention,
            transparentBackground: false,
            new AiImageSize(target.Width, target.Height)) is not null;
    }

    private ArtworkGenerationReadiness EvaluateArtworkReadiness()
    {
        var artworkProfileReady = _aiConfiguration is not null
            && AiConfigurationResolver.ResolveArtwork(_aiConfiguration.Current, _aiConfiguration.AvailableModels).Availability == AiConfigurationAvailability.Ready;
        var hasActiveTarget = _selectedArtworkTargetId is Guid targetId
            && ArtworkTargets.Any(target => target.Id == targetId);
        return ArtworkGenerationReadinessPolicy.Evaluate(
            !IsReadOnly,
            artworkProfileReady,
            HasCompatibleArtworkEndpoint(transparentBackground: false),
            HasConfiguration,
            hasActiveTarget,
            _isDesignTriangleComplete,
            _hasDefaultRowWithSelectedColor);
    }

    private void NotifyArtworkCapabilityState()
    {
        OnPropertyChanged(nameof(ArtworkStyleGuidance));
        OnPropertyChanged(nameof(ArtworkGenerationGuidance));
        OnPropertyChanged(nameof(CanGenerateArtwork));
        OnPropertyChanged(nameof(CanAdjustExistingArtwork));
        OnPropertyChanged(nameof(ArtworkAdjustmentAvailabilityMessage));
        OnPropertyChanged(nameof(CanUseTransparentBackground));
        GenerateArtworkCommand.NotifyCanExecuteChanged();
        AdjustExistingArtworkCommand.NotifyCanExecuteChanged();
    }

    private void SetPreviewImage(byte[] png)
    {
        PreviewBitmap?.Dispose();
        PreviewStream?.Dispose();
        PreviewStream = new MemoryStream(png, writable: false);
        PreviewBitmap = new Bitmap(PreviewStream);
    }

    private void NotifyArtworkPreviewState()
    {
        OnPropertyChanged(nameof(ArtworkSourceBounds));
        OnPropertyChanged(nameof(DraftArtworkBounds));
        OnPropertyChanged(nameof(PreviewCanvasWidth));
        OnPropertyChanged(nameof(PreviewCanvasHeight));
        OnPropertyChanged(nameof(IsFinalArtworkPreview));
        OnPropertyChanged(nameof(IsArtworkAdjustmentMode));
        OnPropertyChanged(nameof(PreviewImageOpacity));
        OnPropertyChanged(nameof(IsArtworkAdjustmentDirty));
        OnPropertyChanged(nameof(HasVisibleArtwork));
        OnPropertyChanged(nameof(CanBeginArtworkAdjustment));
        OnPropertyChanged(nameof(CanApplyArtworkAdjustment));
        OnPropertyChanged(nameof(CanCancelArtworkAdjustment));
    }

    private void InvalidateArtworkOperation()
    {
        Interlocked.Increment(ref _artworkOperationGeneration);
        _artworkCts?.Cancel();
    }

    private bool IsCurrentArtworkOperation(long generation, Guid itemId, Guid targetId, CancellationToken cancellationToken) =>
        !_isDisposed
        && !cancellationToken.IsCancellationRequested
        && generation == Volatile.Read(ref _artworkOperationGeneration)
        && itemId == _itemId
        && targetId == _selectedArtworkTargetId;

    private void ClearPendingRecovery()
    {
        _pendingRecoveryOffering = null;
        _selectedRecoveryOffering = null;
        OnPropertyChanged(nameof(SelectedRecoveryOffering));
        IsRecoveryConfirmationVisible = false;
        RecoveryConfirmationMessage = string.Empty;
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed record ArtworkContrastChoice(ArtworkContrast Value, string Label);

/// <summary>Kind of removal pending user confirmation.</summary>

