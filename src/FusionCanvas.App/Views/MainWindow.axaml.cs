using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaVirtualDataGrid.Core;
using FusionCanvas.App.Assets;
using FusionCanvas.App.Groups;
using FusionCanvas.App.Ideation;
using FusionCanvas.App.IssueReporting;
using FusionCanvas.App.Items;
using FusionCanvas.App.Items.Import;
using FusionCanvas.App.Navigation;
using FusionCanvas.App.Settings;
using FusionCanvas.App.Versioning;
using FusionCanvas.App.StageTools;
using FusionCanvas.App.Stores;
using FusionCanvas.App.Workspace;
using FusionCanvas.Domain.Workspace;
using FusionCanvas.Application.Groups;
using FusionCanvas.Application.Items;
using FusionCanvas.Application.Items.Import;
using FusionCanvas.Application.Settings;
using FusionCanvas.Application.WorkspaceTree;

namespace FusionCanvas.App.Views;

public partial class MainWindow : Window
{
    private MainWindowWindowCoordinator _windowCoordinator = null!;
    private PointerPressedEventArgs? _dragPointerArgs;
    private WorkspaceTreeNodeViewModel? _dragNode;
    private IReadOnlyList<WorkspaceTreeSelection>? _dragSelections;
    private Avalonia.Point _dragStart;
    private WorkspaceTreeNodeViewModel? _dropTarget;
    private SettingsViewModel? _settings;
    private WindowLayoutSettings? _normalLayout;
    private bool _layoutReady;
    private bool _applyingLayout;
    private volatile bool _dispatcherCallbacksDisabled;
    private FusionCanvas.Application.Items.Import.IItemCsvCodec? _itemCsvImportCodec;
    private DesignStageToolViewModel? _subscribedDesignTool;
    private ListingStageToolViewModel? _subscribedListingTool;
    private PrintifyListingStageToolViewModel? _subscribedPrintifyTool;
    private ListingColorOptionsWindow? _listingColorOptionsWindow;
    private ManualListingDetailsStageToolViewModel? _subscribedManualListingTool;
    private readonly InMemoryDataProvider<VariantListingTermsViewModel> _manualListingVariantRows = new([]);

    public MainWindow()
    {
        InitializeComponent();
        ManualListingVariantsGrid.ItemsSource = _manualListingVariantRows;
        _windowCoordinator = new MainWindowWindowCoordinator(this, WorkspaceTreeControl, SettingsRailButton, WorkspaceSelectorButton, ReportIssueRailButton);
        WorkspaceTreeControl.AddHandler(PointerPressedEvent, OnWorkspaceTreePointerPressed, RoutingStrategies.Tunnel);
        WorkspaceTreeControl.AddHandler(KeyDownEvent, OnWorkspaceTreeKeyDown, RoutingStrategies.Tunnel);
        DataContextChanged += OnStageToolDataContextChanged;
        InitializeWindowLayout(null);
    }

    public MainWindow(AppServices services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        InitializeComponent();
        ManualListingVariantsGrid.ItemsSource = _manualListingVariantRows;
        _windowCoordinator = new MainWindowWindowCoordinator(this, WorkspaceTreeControl, SettingsRailButton, WorkspaceSelectorButton, ReportIssueRailButton);
        WorkspaceTreeControl.AddHandler(PointerPressedEvent, OnWorkspaceTreePointerPressed, RoutingStrategies.Tunnel);
        WorkspaceTreeControl.AddHandler(KeyDownEvent, OnWorkspaceTreeKeyDown, RoutingStrategies.Tunnel);
        DataContextChanged += OnStageToolDataContextChanged;
        InitializeWindowLayout(services.Settings);
        var viewModel = MainWindowViewModel.CreateForDefaultWorkspace(
            services.Settings,
            services.AiTextGeneration,
            artworkProvider: services.AiImageGeneration,
            telemetry: services.Telemetry,
            cancellationToken: cancellationToken);
        _itemCsvImportCodec = services.ItemCsvImportCodec;
        if (services.PrintifyCredentials is { } printifyCredentials && services.PrintifyVerifier is { } printifyVerifier && services.PrintifyCatalogClient is { } catalogClient)
            viewModel.StoreManagement.ConfigurePrintify(printifyCredentials, printifyVerifier, catalogClient, services.Telemetry);
        viewModel.WorkspaceManagement.PackagePicker = new AvaloniaWorkspacePackagePicker(StorageProvider);
        viewModel.Settings.Telemetry.SetExportFilePicker(new AvaloniaTelemetryExportFilePicker(StorageProvider));
        viewModel.WorkspaceTree.FilePicker = new FusionCanvas.App.Items.AvaloniaItemCsvFilePicker(StorageProvider);
        viewModel.ListingTool.FilePicker = new AvaloniaMockupFilePicker(StorageProvider);
        viewModel.WorkspaceTree.CsvCodec = services.ItemCsvExportCodec;
        viewModel.StoreManagement.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(StoreManagementViewModel.IsStoreEditorOpen))
            {
                // StoreEditorWindow updates this property from its Closing handler.
                // Defer synchronization until that close has completed so we do not
                // re-enter Window.Close while Avalonia is still processing Closing.
                PostToDispatcher(
                    () => _windowCoordinator.SyncStoreEditorWindow(viewModel.StoreManagement),
                    DispatcherPriority.Background);
            }
        };
        viewModel.WorkspaceManagement.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(WorkspaceManagementViewModel.IsWorkspaceManagementOpen))
            {
                PostToDispatcher(() => _windowCoordinator.SyncWorkspaceManagementWindow(viewModel.WorkspaceManagement), DispatcherPriority.Background);
            }
        };
        viewModel.AssetsManagement.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(AssetsViewModel.IsOpen))
            {
                PostToDispatcher(() => _windowCoordinator.SyncAssetsWindow(viewModel.AssetsManagement), DispatcherPriority.Background);
            }
        };
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(MainWindowViewModel.IsStatusConfirmationVisible)
                && viewModel.IsStatusConfirmationVisible)
            {
                PostToDispatcher(() => CancelStatusChangeButton.Focus(), DispatcherPriority.Input);
            }
        };
        viewModel.Ideation.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(IdeationViewModel.IsOpen))
            {
                PostToDispatcher(() => _windowCoordinator.SyncIdeationWindow(viewModel.Ideation), DispatcherPriority.Background);
            }
        };
        viewModel.Settings.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(SettingsViewModel.IsOpen))
            {
                // SettingsWindow updates this property from its Closing handler.
                // Defer synchronization until that close has completed so native
                // geometry can be captured without re-entering Window.Close.
                PostToDispatcher(
                    () => _windowCoordinator.SyncSettingsWindow(viewModel.Settings),
                    DispatcherPriority.Background);
            }
        };
        viewModel.Settings.ArtworkStylesManagementRequested += OnSettingsArtworkStylesRequested;
        viewModel.Settings.Telemetry.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(WorkspaceTelemetrySettingsViewModel.IsDebugWindowOpen))
            {
                PostToDispatcher(() => _windowCoordinator.SyncTelemetryDebugWindow(viewModel.Settings.Telemetry), DispatcherPriority.Background);
            }
        };
        DataContext = viewModel;
        viewModel.DesignTool.AddArtworkStyleRequested += OnDesignAddArtworkStyleRequested;
        viewModel.Settings.Updates.StartBackgroundCheck();
        _windowCoordinator.SyncSettingsWindow(viewModel.Settings);
        _windowCoordinator.SyncWorkspaceManagementWindow(viewModel.WorkspaceManagement);
        _windowCoordinator.SyncStoreEditorWindow(viewModel.StoreManagement);
        _windowCoordinator.SyncAssetsWindow(viewModel.AssetsManagement);
        _windowCoordinator.SyncIdeationWindow(viewModel.Ideation);
        _windowCoordinator.SyncTelemetryDebugWindow(viewModel.Settings.Telemetry);
    }

    private void OnStageToolDataContextChanged(object? sender, EventArgs e)
    {
        if (_subscribedDesignTool is not null)
        {
            _subscribedDesignTool.PropertyChanged -= OnDesignToolPropertyChanged;
        }

        if (_subscribedListingTool is not null)
        {
            _subscribedListingTool.PropertyChanged -= OnListingToolPropertyChanged;
        }

        if (_subscribedPrintifyTool is not null)
        {
            _subscribedPrintifyTool.PropertyChanged -= OnPrintifyToolPropertyChanged;
        }

        SubscribeManualListingTool(null);

        _subscribedDesignTool = (DataContext as MainWindowViewModel)?.DesignTool;
        if (_subscribedDesignTool is not null)
        {
            _subscribedDesignTool.PropertyChanged += OnDesignToolPropertyChanged;
        }

        _subscribedListingTool = (DataContext as MainWindowViewModel)?.ListingTool;
        if (_subscribedListingTool is not null)
        {
            _subscribedListingTool.PropertyChanged += OnListingToolPropertyChanged;
        }

        _subscribedPrintifyTool = (DataContext as MainWindowViewModel)?.PrintifyTool;
        if (_subscribedPrintifyTool is not null)
        {
            _subscribedPrintifyTool.PropertyChanged += OnPrintifyToolPropertyChanged;
        }

        SubscribeManualListingTool((DataContext as MainWindowViewModel)?.ManualListingDetailsTool);
    }

    private void SubscribeManualListingTool(ManualListingDetailsStageToolViewModel? tool)
    {
        if (_subscribedManualListingTool is not null)
        {
            _subscribedManualListingTool.Variants.CollectionChanged -= OnManualListingVariantsChanged;
        }

        _subscribedManualListingTool = tool;
        if (_subscribedManualListingTool is not null)
        {
            _subscribedManualListingTool.Variants.CollectionChanged += OnManualListingVariantsChanged;
        }

        RefreshManualListingVariantRows();
    }

    private void OnManualListingVariantsChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => RefreshManualListingVariantRows();

    private void RefreshManualListingVariantRows()
        => _manualListingVariantRows.Reset(_subscribedManualListingTool?.Variants.ToArray() ?? []);

    private void OnDesignToolPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (sender is not DesignStageToolViewModel designTool)
        {
            return;
        }

        if (args.PropertyName == nameof(DesignStageToolViewModel.ShowPreviewDialog))
        {
            PostToDispatcher(() => _windowCoordinator.SyncDesignPreviewWindow(designTool), DispatcherPriority.Background);
        }
        else if (args.PropertyName == nameof(DesignStageToolViewModel.ShowColorRemovalDialog))
        {
            PostToDispatcher(() => _windowCoordinator.SyncGlobalColorRemovalWindow(designTool), DispatcherPriority.Background);
        }
        else if (args.PropertyName == nameof(DesignStageToolViewModel.IsRecoveryConfirmationVisible)
            && designTool.IsRecoveryConfirmationVisible)
        {
            PostToDispatcher(() => ConfirmConfigurationRecoveryButton.Focus(), DispatcherPriority.Background);
        }
    }

    private void OnListingToolPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (sender is ListingStageToolViewModel listingTool
            && args.PropertyName == nameof(ListingStageToolViewModel.ShowPreviewDialog))
        {
            PostToDispatcher(() => _windowCoordinator.SyncMockupPreviewWindow(listingTool), DispatcherPriority.Background);
        }
    }

    private void OnPrintifyToolPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (sender is not PrintifyListingStageToolViewModel tool
            || args.PropertyName != nameof(PrintifyListingStageToolViewModel.IsMoreOptionsVisible)) return;

        PostToDispatcher(() =>
        {
            if (tool.IsMoreOptionsVisible)
            {
                if (_listingColorOptionsWindow is { IsVisible: true }) return;
                var dialog = new ListingColorOptionsWindow { DataContext = tool };
                _listingColorOptionsWindow = dialog;
                dialog.Closed += (_, _) =>
                {
                    if (ReferenceEquals(_listingColorOptionsWindow, dialog)) _listingColorOptionsWindow = null;
                    if (tool.IsMoreOptionsVisible) tool.CancelMoreOptionsCommand.Execute(null);
                    Dispatcher.UIThread.Post(() => ListingMoreOptionsButton.Focus(), DispatcherPriority.Input);
                };
                _ = dialog.ShowDialog(this);
            }
            else if (_listingColorOptionsWindow is { IsVisible: true } dialog)
            {
                dialog.Close();
            }
        }, DispatcherPriority.Background);
    }

    private void InitializeWindowLayout(SettingsViewModel? settings)
    {
        _settings = settings;
        _windowCoordinator.SetSettings(settings);
        Opened += OnWindowOpened;
        Closing += OnWindowClosing;
        Closed += OnWindowClosed;
        Dispatcher.UIThread.ShutdownStarted += OnDispatcherShutdownStarted;
        SizeChanged += (_, _) => CaptureNormalLayout();
        PositionChanged += (_, _) => CaptureNormalLayout();
    }

    private void OnWindowOpened(object? sender, EventArgs e)
    {
        _layoutReady = true;
        var saved = _settings?.WindowLayout;
        if (saved is not null && TryNormalizeLayout(saved, out var normalized))
        {
            _applyingLayout = true;
            try
            {
                Width = normalized.Width;
                Height = normalized.Height;
                Position = new PixelPoint(normalized.PositionX, normalized.PositionY);
                MainLayoutGrid.ColumnDefinitions[1].Width =
                    new GridLength(normalized.NavigationWidth, GridUnitType.Pixel);
            }
            finally
            {
                _applyingLayout = false;
            }
        }

        MainLayoutGrid.ColumnDefinitions[1].PropertyChanged += OnNavigationColumnChanged;
        CaptureNormalLayout();
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        CaptureNormalLayout();
        if (_settings is not null && _normalLayout is not null)
        {
            _settings.UpdateWindowLayout(_normalLayout);
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _dispatcherCallbacksDisabled = true;
        Dispatcher.UIThread.ShutdownStarted -= OnDispatcherShutdownStarted;
        SubscribeManualListingTool(null);
        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.Dispose();
        }
    }

    private void OnDispatcherShutdownStarted(object? sender, EventArgs e)
        => _dispatcherCallbacksDisabled = true;

    internal void PostToDispatcher(Action callback, DispatcherPriority priority)
    {
        ArgumentNullException.ThrowIfNull(callback);
        if (_dispatcherCallbacksDisabled)
        {
            return;
        }

        try
        {
            Dispatcher.UIThread.Post(
                () =>
                {
                    if (!_dispatcherCallbacksDisabled)
                    {
                        callback();
                    }
                },
                priority);
        }
        catch (InvalidOperationException) when (_dispatcherCallbacksDisabled)
        {
            // The dispatcher can reject a post while shutdown is racing with
            // the final boundary check above.
        }
    }

    private void OnNavigationColumnChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        => CaptureNormalLayout();

    private bool TryNormalizeLayout(WindowLayoutSettings saved, out WindowLayoutSettings normalized)
    {
        var screens = Screens.All
            .Where(screen => screen.WorkingArea.Width > 0 && screen.WorkingArea.Height > 0)
            .Select(screen => new ScreenLayoutInfo(screen.WorkingArea, screen.Scaling, screen.IsPrimary))
            .ToArray();
        return MainWindowLayoutNormalizer.TryNormalize(
            saved,
            screens,
            MinWidth,
            MinHeight,
            out normalized);
    }

    private void CaptureNormalLayout()
    {
        var navigationColumn = MainLayoutGrid.ColumnDefinitions[1];
        var navigationWidth = navigationColumn.ActualWidth;
        if (!double.IsFinite(navigationWidth) || navigationWidth <= 0)
        {
            navigationWidth = navigationColumn.Width.Value;
        }

        if (!_layoutReady || _applyingLayout ||
            !MainWindowLayoutNormalizer.TryCapture(
                WindowState,
                Position,
                Width,
                Height,
                navigationWidth,
                MinWidth,
                MinHeight,
                out var layout))
        {
            return;
        }

        _normalLayout = layout;
    }

    private void OnWorkspaceTreePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not TreeView tree ||
            DataContext is not MainWindowViewModel viewModel ||
            e.Source is not Visual source)
        {
            return;
        }

        var point = e.GetCurrentPoint(tree);
        var treeItem = source is TreeViewItem item
            ? item
            : source.GetVisualAncestors().OfType<TreeViewItem>().FirstOrDefault();
        var isExpanderSource = source is ToggleButton || source.GetVisualAncestors().OfType<ToggleButton>().Any();
        if (point.Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed)
        {
            var expander = treeItem?.GetVisualDescendants()
                .OfType<ToggleButton>()
                .Select(button => new { Button = button, Node = button.DataContext as WorkspaceTreeNodeViewModel })
                .FirstOrDefault(candidate => candidate.Node is { HasChildren: true } &&
                    (isExpanderSource
                        ? IsWithinExpanderHitTarget(e, candidate.Button)
                        : IsWithinExpanderExtension(e, candidate.Button)));
            if (expander?.Node is { } expandedNode)
            {
                expandedNode.IsExpanded = !expandedNode.IsExpanded;
                e.Handled = true;
                return;
            }
        }

        var row = (source as Border)?.Classes.Contains("treeRow") == true
            ? (Border)source
            : source.GetVisualAncestors().OfType<Border>().FirstOrDefault(border => border.Classes.Contains("treeRow"));
        if (row?.DataContext is not WorkspaceTreeNodeViewModel node || node.IsEditing)
        {
            return;
        }

        if (point.Properties.PointerUpdateKind == PointerUpdateKind.MiddleButtonPressed)
        {
            viewModel.WorkspaceTree.OpenInTabPreservingSelection(node);
            e.Handled = true;
        }
        else if (point.Properties.PointerUpdateKind == PointerUpdateKind.RightButtonPressed)
        {
            viewModel.WorkspaceTree.PrepareContextSelection(node);
            e.Handled = true;
        }
        else if (point.Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed)
        {
            var controlPressed = e.KeyModifiers.HasFlag(KeyModifiers.Control);
            var shiftPressed = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            var dragSelections = node.EntityKind is WorkspaceEntityKind.Group or WorkspaceEntityKind.Item
                ? viewModel.WorkspaceTree.GetDragSelections(node)
                : null;
            viewModel.WorkspaceTree.SelectNodeWithModifiers(node, controlPressed && !shiftPressed, shiftPressed, controlPressed);
            e.Handled = true;

            if (node.EntityKind is WorkspaceEntityKind.Group or WorkspaceEntityKind.Item)
            {
                _dragPointerArgs = e;
                _dragNode = node;
                _dragSelections = dragSelections;
                _dragStart = e.GetPosition(row);
            }
        }
    }

    private static bool IsWithinExpanderHitTarget(PointerPressedEventArgs e, ToggleButton expander)
    {
        const double ExpanderHitTargetSize = 44;
        var position = e.GetPosition(expander);
        var horizontalPadding = Math.Max(0, (ExpanderHitTargetSize - expander.Bounds.Width) / 2);
        var verticalPadding = Math.Max(0, (ExpanderHitTargetSize - expander.Bounds.Height) / 2);
        return position.X >= -horizontalPadding && position.X <= expander.Bounds.Width + horizontalPadding &&
               position.Y >= -verticalPadding && position.Y <= expander.Bounds.Height + verticalPadding;
    }

    private static bool IsWithinExpanderExtension(PointerPressedEventArgs e, ToggleButton expander)
    {
        const double ExpanderHitTargetSize = 44;
        var position = e.GetPosition(expander);
        var horizontalPadding = Math.Max(0, (ExpanderHitTargetSize - expander.Bounds.Width) / 2);
        return position.X >= -horizontalPadding &&
               position.X <= expander.Bounds.Width + horizontalPadding &&
               position.Y >= 0 && position.Y <= expander.Bounds.Height;
    }

    private async void OnTreeNodePointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragPointerArgs is null || _dragNode is null || sender is not Control control)
        {
            return;
        }

        var point = e.GetCurrentPoint(control);
        if (!point.Properties.IsLeftButtonPressed ||
            Math.Abs(point.Position.X - _dragStart.X) + Math.Abs(point.Position.Y - _dragStart.Y) < 6)
        {
            return;
        }

        var transfer = new DataTransfer();
        var selections = _dragSelections
            ?? [new WorkspaceTreeSelection(_dragNode.EntityKind, _dragNode.EntityId)];
        transfer.Add(DataTransferItem.CreateText(
            $"FusionCanvasSelection|{string.Join(',', selections.Select(selection => $"{selection.Kind}:{selection.Id}"))}"));
        var pressedArgs = _dragPointerArgs;
        _dragPointerArgs = null;
        _dragNode = null;
        _dragSelections = null;
        await DragDrop.DoDragDropAsync(pressedArgs, transfer, DragDropEffects.Move);
    }

    private void OnTreeNodeDragOver(object? sender, DragEventArgs e)
    {
        ClearDropTarget();
        if (DataContext is MainWindowViewModel viewModel &&
            TryGetDraggedSelections(e, out var sources) &&
            sender is Control { DataContext: WorkspaceTreeNodeViewModel { EntityKind: WorkspaceEntityKind.Niche or WorkspaceEntityKind.Group } target } control)
        {
            var placement = sources.Any(source => source.Kind == WorkspaceEntityKind.Item)
                ? new GroupPlacement()
                : PlacementFor(target, control, e);
            if (viewModel.WorkspaceTree.CanDrop(sources, target, placement, out var error))
            {
                viewModel.WorkspaceTree.ShowDropFeedback(null);
                _dropTarget = target;
                target.IsDropBefore = placement.Kind == GroupPlacementKind.Before;
                target.IsDropAfter = placement.Kind == GroupPlacementKind.After;
                target.IsDropTarget = placement.Kind == GroupPlacementKind.Append;

                e.DragEffects = DragDropEffects.Move;
            }
            else
            {
                viewModel.WorkspaceTree.ShowDropFeedback(error);
                e.DragEffects = DragDropEffects.None;
            }
        }
        else
        {
            e.DragEffects = DragDropEffects.None;
        }

        e.Handled = true;
    }

    private void OnTreeNodeDragLeave(object? sender, DragEventArgs e) => ClearDropTarget();

    private async void OnTreeNodeDrop(object? sender, DragEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel ||
            sender is not Control { DataContext: WorkspaceTreeNodeViewModel target } control ||
            !TryGetDraggedSelections(e, out var sources) ||
            sources.Any(source => source.Id == target.EntityId))
        {
            return;
        }

        var placement = sources.Any(source => source.Kind == WorkspaceEntityKind.Item)
            ? new GroupPlacement()
            : PlacementFor(target, control, e);

        if (sources.Count == 1)
        {
            await ExecuteWorkspaceTreeCommandAsync(viewModel, cancellationToken =>
                viewModel.WorkspaceTree.MoveAsync(sources[0].Kind, sources[0].Id, target, placement, cancellationToken));
        }
        else
        {
            await ExecuteWorkspaceTreeCommandAsync(viewModel, cancellationToken =>
                viewModel.WorkspaceTree.MoveSelectionAsync(sources, target, placement, cancellationToken));
        }
        ClearDropTarget();
        e.Handled = true;
    }

    private static Task ExecuteWorkspaceTreeCommandAsync(
        MainWindowViewModel viewModel,
        Func<CancellationToken, Task> operation) =>
        viewModel.WorkspaceTree.ExecuteTrackedCommandAsync(operation);

    private void ClearDropTarget()
    {
        if (_dropTarget is null)
        {
            return;
        }

        _dropTarget.IsDropTarget = false;
        _dropTarget.IsDropBefore = false;
        _dropTarget.IsDropAfter = false;
        _dropTarget = null;
    }

    private static bool TryGetDraggedEntity(DragEventArgs e, out WorkspaceEntityKind kind, out Guid entityId)
    {
        kind = default;
        entityId = default;
        var parts = e.DataTransfer.TryGetText()?.Split(':', 2);
        return parts is { Length: 2 } && Enum.TryParse(parts[0], out kind) && Guid.TryParse(parts[1], out entityId);
    }

    private static bool TryGetDraggedSelections(DragEventArgs e, out IReadOnlyList<WorkspaceTreeSelection> selections)
    {
        selections = [];
        var text = e.DataTransfer.TryGetText();
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        if (!text.StartsWith("FusionCanvasSelection|", StringComparison.Ordinal))
        {
            return TryGetDraggedEntity(e, out var kind, out var id) &&
                   (selections = [new WorkspaceTreeSelection(kind, id)]) is not null;
        }

        var parsed = text["FusionCanvasSelection|".Length..]
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(value => value.Split(':', 2))
            .Where(parts => parts.Length == 2 && Enum.TryParse(parts[0], out WorkspaceEntityKind _) && Guid.TryParse(parts[1], out _))
            .Select(parts => new WorkspaceTreeSelection(Enum.Parse<WorkspaceEntityKind>(parts[0]), Guid.Parse(parts[1])))
            .ToArray();
        selections = parsed;
        return parsed.Length > 0;
    }

    private static GroupPlacement PlacementFor(
        WorkspaceTreeNodeViewModel target,
        Control control,
        DragEventArgs e)
    {
        var position = e.GetPosition(control).Y / Math.Max(control.Bounds.Height, 1);
        return WorkspaceTreeDropPlacementResolver.Resolve(target.EntityKind, target.EntityId, position);
    }

    private void OnDetailsFieldLostFocus(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.CommitActiveDetailsEdits();
        }
    }

    private async void OnArtworkPromptLostFocus(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            await viewModel.DesignTool.SaveArtworkPromptAsync();
        }
    }

    private async void OnSettingsArtworkStylesRequested(object? sender, EventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel
            || viewModel.ArtworkStyleManagement is not { } service
            || viewModel.Settings.ActiveWorkspaceId is not Guid workspaceId) return;
        await _windowCoordinator.OpenArtworkStyleManagementAsync(service, workspaceId);
    }

    private async void OnDesignAddArtworkStyleRequested(object? sender, EventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel
            || viewModel.ArtworkStyleManagement is not { } service
            || viewModel.Settings.ActiveWorkspaceId is not Guid workspaceId) return;
        var styleId = await _windowCoordinator.OpenArtworkStyleManagementAsync(service, workspaceId, closeAfterSave: true);
        if (styleId is Guid selectedStyleId)
            await viewModel.DesignTool.SaveArtworkStyleSelectionAsync(selectedStyleId);
    }

    // === Design Stage Tool event handlers ===

    private void OnAddArtworkStyle(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
            viewModel.DesignTool.RequestAddArtworkStyle();
    }

    private async void OnConfirmConfigurationRecovery(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
        {
            return;
        }

        await vm.DesignTool.ConfirmStaleConfigurationRecoveryAsync();
        PostToDispatcher(
            () => (vm.DesignTool.HasStaleConfiguration ? RecoveryOfferingComboBox : DesignConfigurationComboBox).Focus(),
            DispatcherPriority.Background);
    }

    private void OnCancelConfigurationRecovery(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
        {
            return;
        }

        vm.DesignTool.CancelStaleConfigurationRecovery();
        PostToDispatcher(() => RecoveryOfferingComboBox.Focus(), DispatcherPriority.Background);
    }

    private void OnRecoveryConfirmationKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape
            || DataContext is not MainWindowViewModel vm
            || !vm.DesignTool.IsRecoveryConfirmationVisible)
        {
            return;
        }

        vm.DesignTool.CancelStaleConfigurationRecovery();
        e.Handled = true;
        PostToDispatcher(() => RecoveryOfferingComboBox.Focus(), DispatcherPriority.Background);
    }

    private async void OnColorToggle(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm || sender is not ToggleButton { DataContext: DesignColorViewModel colorVM } toggle)
            return;
        await vm.DesignTool.ToggleColorAsync(colorVM.ColorValue, toggle.IsChecked ?? false);
    }

    private async void OnMakeSpecificForColor(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm || sender is not Button { Tag: string colorValue } btn)
            return;
        await vm.DesignTool.MakeSpecificForColorAsync(colorValue);
    }

    private void OnRemoveSpecificRow(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm || sender is not Button { Tag: Guid rowId })
            return;
        vm.DesignTool.RequestRemoveSpecificRow(rowId);
        BringDesignRemovalConfirmationIntoView();
    }

    private void OnSlotDragOver(object? sender, DragEventArgs e)
    {
        if (sender is not Border { DataContext: DesignSlotViewModel { IsReadOnly: false } })
            return;
        // Accept file drops (validation happens on drop)
        e.DragEffects = DragDropEffects.Copy;
        e.Handled = true;
    }

    private async void OnSlotDrop(object? sender, DragEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
            return;
        var slotVm = FindSlotViewModel(sender);
        if (slotVm is null)
            return;

        var files = e.DataTransfer?.TryGetFiles();
        if (files is null || files.Length == 0)
            return;

        var file = files[0];
        var path = file.TryGetLocalPath();
        if (path is null)
        {
            vm.DesignTool.ErrorMessage = "Could not read the dropped file path.";
            e.Handled = true;
            return;
        }

        await AssignSlotImageFromPathAsync(vm, slotVm, path);
        e.Handled = true;
    }

    private async void OnBrowseSlotImage(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm
            || sender is not Button
            || !StorageProvider.CanOpen)
        {
            return;
        }

        var slotVm = FindSlotViewModel(sender);
        if (slotVm is null)
            return;

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = slotVm.HasImage ? "Replace final design artwork" : "Browse final design artwork",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("PNG final design artwork") { Patterns = ["*.png"] },
                FilePickerFileTypes.All
            ]
        });

        if (files.Count == 1 && files[0].TryGetLocalPath() is { } path)
        {
            await AssignSlotImageFromPathAsync(vm, slotVm, path);
        }
    }

    private static async Task AssignSlotImageFromPathAsync(
        MainWindowViewModel vm,
        DesignSlotViewModel slotVm,
        string path)
    {
        var rowVM = vm.DesignTool.Rows.FirstOrDefault(r => r.Slots.Contains(slotVm));
        if (rowVM is null)
            return;

        vm.DesignTool.ErrorMessage = null;
        await vm.DesignTool.AssignSlotImageAsync(rowVM.RowId, slotVm.DesignAreaId, path);
    }

    private static DesignSlotViewModel? FindSlotViewModel(object? sender)
    {
        // The slot actions carry their item explicitly in Tag. Prefer that over
        // walking the visual tree, since templated controls may be hosted under
        // presenters that do not expose the slot on a Border ancestor.
        if (sender is Control { Tag: DesignSlotViewModel taggedSlot })
            return taggedSlot;
        if (sender is Control { DataContext: DesignSlotViewModel contextualSlot })
            return contextualSlot;
        if (sender is Border { DataContext: DesignSlotViewModel slot })
            return slot;
        // Walk visual tree
        for (var element = sender as Avalonia.Visual; element is not null; element = element.GetVisualParent())
        {
            if (element is Border { DataContext: DesignSlotViewModel s })
                return s;
        }
        return null;
    }

    private async void OnViewSlotImage(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
            return;
        var slot = FindSlotViewModel(sender);
        if (slot is null)
        {
            vm.DesignTool.ErrorMessage = "Could not identify the selected design artwork slot.";
            return;
        }

        if (slot.AssetId is null)
        {
            vm.DesignTool.ErrorMessage = "This design artwork slot has no assigned image to preview.";
            return;
        }

        if (slot.VariantRowId is not Guid rowId)
        {
            vm.DesignTool.ErrorMessage = "Could not identify the artwork variant for this slot.";
            return;
        }

        await vm.DesignTool.PreviewSlotImageAsync(rowId, slot.DesignAreaId);
        if (vm.DesignTool.ShowPreviewDialog && sender is Control invokingControl)
            _windowCoordinator.SetDesignPreviewFocusTarget(invokingControl);
    }

    private void OnRemoveSlotImage(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
            return;
        var slot = FindSlotViewModel(sender);
        if (slot is null)
            return;
        var rowVM = vm.DesignTool.Rows.FirstOrDefault(r => r.Slots.Contains(slot));
        if (rowVM is null)
            return;

        vm.DesignTool.RequestRemoveSlotImage(rowVM.RowId, slot.DesignAreaId);
        BringDesignRemovalConfirmationIntoView();
    }

    private async void OnExportSlotImage(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
            return;
        var slot = FindSlotViewModel(sender);
        if (slot is null || slot.AssetId is null)
            return;
        var rowVM = vm.DesignTool.Rows.FirstOrDefault(r => r.Slots.Contains(slot));
        if (rowVM is null)
            return;

        if (!StorageProvider.CanSave)
            return;

        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export slot image",
            DefaultExtension = ".png",
            FileTypeChoices = [new FilePickerFileType("PNG image") { Patterns = ["*.png"] }]
        });

        if (file?.TryGetLocalPath() is { } path)
        {
            await vm.DesignTool.ExportSlotImageAsync(rowVM.RowId, slot.DesignAreaId, path);
        }
    }

    private async void OnExportSupportingImage(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
            return;
        var slot = FindSupportingImageViewModel(sender);
        if (slot?.AssetId is null)
            return;

        if (!StorageProvider.CanSave)
            return;

        // Compute default extension from the actual managed file
        var ext = slot.ThumbnailPath is not null
            ? Path.GetExtension(slot.ThumbnailPath)?.TrimStart('.')
            : null;
        if (string.IsNullOrEmpty(ext)) ext = "png";

        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export supporting image",
            DefaultExtension = $".{ext}",
            FileTypeChoices = [new FilePickerFileType("Image files") { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.svg", "*.gif", "*.bmp"] }]
        });

        if (file?.TryGetLocalPath() is { } path)
        {
            await vm.DesignTool.ExportSupportingImageAsync(slot.AssetId.Value, path);
        }
    }

    private async void OnConfirmRemoval(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
            return;
        await vm.DesignTool.ConfirmPendingRemovalAsync();
    }

    private void OnCancelRemoval(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
            return;
        vm.DesignTool.CancelPendingRemoval();
    }

    private async void OnImportSupportingImage(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm
            || vm.ItemInspector.LoadedItemId is not Guid itemId
            || !StorageProvider.CanOpen)
        {
            return;
        }

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import supporting image",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Image files") { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.svg", "*.gif", "*.bmp"] },
                FilePickerFileTypes.All
            ]
        });

        if (files.Count == 1 && files[0].TryGetLocalPath() is { } path)
        {
            await vm.DesignTool.ImportSupportingImageAsync(path);
        }
    }

    private async void OnViewSupportingImage(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
            return;
        var slot = FindSupportingImageViewModel(sender);
        if (slot?.AssetId is null)
            return;
        vm.DesignTool.PreviewSupportingImage(slot.AssetId.Value, slot.ThumbnailPath);
    }

    private async void OnRemoveColorFromImage(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
            return;
        var slot = FindSlotViewModel(sender);
        if (slot?.AssetId is not Guid assetId)
            return;

        await vm.DesignTool.OpenColorRemovalAsync(assetId, slot.AreaName);
    }

    private void OnRemoveSupportingImage(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
            return;
        var slot = FindSupportingImageViewModel(sender);
        if (slot?.AssetId is null)
            return;
        vm.DesignTool.RequestRemoveSupportingImage(slot.AssetId.Value);
        BringDesignRemovalConfirmationIntoView();
    }

    private void BringDesignRemovalConfirmationIntoView()
    {
        // Let the IsVisible binding and layout update before calculating the
        // panel's bounds for the containing ScrollViewer.
        Dispatcher.UIThread.Post(() =>
        {
            if (DesignRemovalConfirmationPanel.IsVisible)
                DesignRemovalConfirmationPanel.BringIntoView();
        }, DispatcherPriority.Loaded);
    }

    private static DesignSlotViewModel? FindSupportingImageViewModel(object? sender)
    {
        if (sender is Control { DataContext: DesignSlotViewModel slot })
            return slot;
        for (var element = sender as Avalonia.Visual; element is not null; element = element.GetVisualParent())
        {
            if (element is Control { DataContext: DesignSlotViewModel s })
                return s;
        }
        return null;
    }

    private void OnTreeEditorAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is TextBox textBox && textBox.IsVisible)
        {
            PostToDispatcher(() =>
            {
                textBox.Focus();
                textBox.SelectAll();
            }, DispatcherPriority.Input);
        }
    }

    private async void OnTreeEditorKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            await ExecuteWorkspaceTreeCommandAsync(viewModel, cancellationToken =>
                viewModel.WorkspaceTree.CommitEditAsync(e.KeyModifiers.HasFlag(KeyModifiers.Shift), cancellationToken));
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            viewModel.WorkspaceTree.CancelEdit();
            e.Handled = true;
        }
    }

    private async void OnTreeEditorLostFocus(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel && viewModel.WorkspaceTree.HasEditingNode)
        {
            await ExecuteWorkspaceTreeCommandAsync(viewModel, cancellationToken =>
                viewModel.WorkspaceTree.CommitEditAsync(cancellationToken: cancellationToken));
        }
    }

    private void OnWorkspaceTreeKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Home or Key.End) ||
            DataContext is not MainWindowViewModel viewModel ||
            TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox)
        {
            return;
        }

        var node = viewModel.WorkspaceTree.SelectBoundary(e.Key == Key.End);
        if (node is null)
        {
            return;
        }

        var container = WorkspaceTreeControl.TreeContainerFromItem(node) as TreeViewItem;
        container?.BringIntoView();
        container?.Focus(NavigationMethod.Directional);
        e.Handled = true;
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel || TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox)
        {
            return;
        }

        if (e.Key == Key.N && (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Shift)) == (KeyModifiers.Control | KeyModifiers.Shift))
        {
            viewModel.WorkspaceTree.BeginCreateCommand.Execute(null);
        }
        else if (e.Key == Key.L && (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Shift)) == (KeyModifiers.Control | KeyModifiers.Shift))
        {
            viewModel.WorkspaceTree.BeginCreateItemCommand.Execute(null);
        }
        else if (e.Key == Key.F2)
        {
            viewModel.WorkspaceTree.BeginRenameCommand.Execute(null);
            FocusVisibleTreeEditor();
        }
        else if (e.Key == Key.A && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            viewModel.WorkspaceTree.SelectAllVisibleEntities();
        }
        else if (e.Key == Key.C && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            viewModel.WorkspaceTree.CopyCommand.Execute(null);
        }
        else if (e.Key == Key.X && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            viewModel.WorkspaceTree.CutCommand.Execute(null);
        }
        else if (e.Key == Key.V && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            viewModel.WorkspaceTree.PasteCommand.Execute(null);
        }
        else
        {
            return;
        }

        e.Handled = true;
    }

    private void OnWorkspaceChoiceClick(object? sender, RoutedEventArgs e)
    {
        WorkspaceSelectorButton.Flyout?.Hide();
    }

    private void OnSettingsRailClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            _windowCoordinator.SyncSettingsWindow(viewModel.Settings);
        }
    }

    private void OnReportIssueClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            _windowCoordinator.SyncIssueReportingWindow(viewModel.Settings.Telemetry);
        }
    }

    private void OnManageWorkspacesClick(object? sender, RoutedEventArgs e)
    {
        WorkspaceSelectorButton.Flyout?.Hide();
        if (DataContext is MainWindowViewModel viewModel)
        {
            PostToDispatcher(
                () => _windowCoordinator.SyncWorkspaceManagementWindow(viewModel.WorkspaceManagement),
                DispatcherPriority.Background);
        }
    }

    private async void OnContextNewGroup(object? sender, RoutedEventArgs e)
    {
        if (TrySelectContextTopic(sender, out var viewModel, out _))
        {
            await ExecuteWorkspaceTreeCommandAsync(viewModel, viewModel.WorkspaceTree.BeginCreateAsync);
            FocusVisibleTreeEditor();
        }
    }

    private void OnContextOpenInTab(object? sender, RoutedEventArgs e)
    {
        if (TrySelectContextNode(sender, out var viewModel, out var node))
        {
            viewModel.WorkspaceTree.OpenInTabCommand.Execute(node);
        }
    }

    private void OnContextOpenSelectedInTabs(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: WorkspaceTreeNodeViewModel node } &&
            DataContext is MainWindowViewModel viewModel &&
            node.HasMultiSelectionContext)
        {
            viewModel.WorkspaceTree.OpenSelectedInTabsCommand.Execute(null);
        }
    }

    private async void OnContextNewItem(object? sender, RoutedEventArgs e)
    {
        if (TrySelectContextNode(sender, out var viewModel, out _))
        {
            await ExecuteWorkspaceTreeCommandAsync(viewModel, viewModel.WorkspaceTree.BeginCreateItemAsync);
            FocusVisibleTreeEditor();
        }
    }

    private void OnContextRename(object? sender, RoutedEventArgs e)
    {
        if (TrySelectContextNode(sender, out var viewModel, out _))
        {
            viewModel.WorkspaceTree.BeginRename();
            FocusVisibleTreeEditor();
        }
    }

    private void OnContextCopy(object? sender, RoutedEventArgs e)
    {
        if (TrySelectContextNode(sender, out var viewModel, out _))
        {
            viewModel.WorkspaceTree.Copy();
        }
    }

    private void OnContextCut(object? sender, RoutedEventArgs e)
    {
        if (TrySelectContextNode(sender, out var viewModel, out _))
        {
            viewModel.WorkspaceTree.Cut();
        }
    }

    private async void OnContextPaste(object? sender, RoutedEventArgs e)
    {
        if (TrySelectContextNode(sender, out var viewModel, out _))
        {
            await ExecuteWorkspaceTreeCommandAsync(viewModel, viewModel.WorkspaceTree.PasteAsync);
        }
    }

    private async void OnContextDuplicate(object? sender, RoutedEventArgs e)
    {
        if (TrySelectContextNode(sender, out var viewModel, out var node) && node.IsItem)
        {
            await ExecuteWorkspaceTreeCommandAsync(viewModel, viewModel.WorkspaceTree.DuplicateAsync);
        }
    }

    private async void OnContextDuplicateSelected(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: WorkspaceTreeNodeViewModel node } &&
            DataContext is MainWindowViewModel viewModel &&
            node.HasMultiSelectionContext)
        {
            await ExecuteWorkspaceTreeCommandAsync(viewModel, viewModel.WorkspaceTree.DuplicateSelectedAsync);
        }
    }

    private async void OnContextExportSelected(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: WorkspaceTreeNodeViewModel node } &&
            DataContext is MainWindowViewModel viewModel &&
            node.HasMultiSelectionContext)
        {
            await ExecuteWorkspaceTreeCommandAsync(viewModel, viewModel.WorkspaceTree.ExportSelectedAsync);
        }
    }

    private async void OnContextGroupSelected(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { DataContext: WorkspaceTreeNodeViewModel node } ||
            DataContext is not MainWindowViewModel viewModel ||
            !node.HasMultiSelectionContext)
        {
            return;
        }

        var destinations = viewModel.WorkspaceTree.GetGroupDestinationsForSelection();
        var dialog = new GroupSelectionWindow(
            destinations,
            viewModel.WorkspaceTree.GetDefaultGroupDestination(destinations));
        if (await dialog.ShowDialog<bool>(this) && dialog.DataContext is GroupSelectionViewModel selection && selection.SelectedDestination is { } destination)
        {
            await ExecuteWorkspaceTreeCommandAsync(viewModel, cancellationToken =>
                viewModel.WorkspaceTree.GroupSelectedAsync(selection.Name, destination, cancellationToken));
        }
    }

    private async void OnContextArchiveSelected(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { DataContext: WorkspaceTreeNodeViewModel node } ||
            DataContext is not MainWindowViewModel viewModel ||
            !node.HasMultiSelectionContext)
        {
            return;
        }

        var dialog = new GroupActionConfirmationWindow(
            "Archive selected entities",
            $"Archive {node.SelectionCount} selected entities? They can be restored later.");
        if (await dialog.ShowDialog<bool>(this))
        {
            await ExecuteWorkspaceTreeCommandAsync(viewModel, viewModel.WorkspaceTree.ArchiveSelectedAsync);
        }
    }

    private async void OnContextDeleteSelected(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { DataContext: WorkspaceTreeNodeViewModel node } ||
            DataContext is not MainWindowViewModel viewModel ||
            !node.HasMultiSelectionContext)
        {
            return;
        }

        var dialog = new GroupActionConfirmationWindow(
            "Delete selected entities",
            $"Permanently delete {node.SelectionCount} selected entities and any contained descendants? This cannot be undone.");
        if (await dialog.ShowDialog<bool>(this))
        {
            await ExecuteWorkspaceTreeCommandAsync(viewModel, viewModel.WorkspaceTree.DeleteSelectedAsync);
        }
    }

    private void OnContextAssets(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: WorkspaceTreeNodeViewModel node } &&
            DataContext is MainWindowViewModel viewModel &&
            node.HasAssetActions)
        {
            viewModel.WorkspaceTree.SelectNodeCommand.Execute(node);
            viewModel.WorkspaceTree.ManageAssetsCommand.Execute(null);
        }
    }

    private async void OnUpdateRailClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var settings = viewModel.Settings;
        var updates = settings.Updates;

        if (!updates.CanInstallUpdates || BuildIdentity.IsDevelopmentBuild)
        {
            settings.OpenCommand.Execute(null);
            settings.SelectedSection = SettingsSection.About;
            return;
        }

        if (!updates.IsUpdateAvailable || string.IsNullOrWhiteSpace(updates.AvailableVersion))
        {
            return;
        }

        var confirmation = new UpdateInstallConfirmationWindow(updates.AvailableVersion);
        if (!await confirmation.ShowDialog<bool>(this))
        {
            return;
        }

        settings.OpenCommand.Execute(null);
        settings.SelectedSection = SettingsSection.About;
        await updates.DownloadAndInstallAsync();
    }

    private async void OnContextExport(object? sender, RoutedEventArgs e)
    {
        if (TrySelectContextNode(sender, out var viewModel, out var node) &&
            node.EntityKind is WorkspaceEntityKind.Niche or WorkspaceEntityKind.Group)
        {
            await ExecuteWorkspaceTreeCommandAsync(viewModel, cancellationToken =>
                viewModel.WorkspaceTree.ExportCsvAsync(node, cancellationToken));
        }
    }

    private async void OnContextStoreAssets(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            await viewModel.OpenManageStoreAssetsAsync();
        }
    }

    private async void OnContextDelete(object? sender, RoutedEventArgs e)
    {
        if (!TrySelectContextGroup(sender, out var viewModel, out var node))
        {
            return;
        }

        var dialog = new GroupDeleteConfirmationWindow(viewModel.WorkspaceTree.GetDeleteImpact(node.EntityId));
        if (await dialog.ShowDialog<bool>(this))
        {
            await ExecuteWorkspaceTreeCommandAsync(viewModel, cancellationToken =>
                viewModel.WorkspaceTree.DeleteGroupAsync(node.EntityId, ConfirmPermanentDeletion: true, cancellationToken));
        }
    }

    private async void OnContextImport(object? sender, RoutedEventArgs e)
    {
        if (!TrySelectContextTopic(sender, out var viewModel, out var node))
        {
            return;
        }

        var topic = new ItemTopicReference(
            node.EntityKind == WorkspaceEntityKind.Group
                ? WorkspaceEntityKind.Group
                : WorkspaceEntityKind.Niche,
            node.EntityId);
        if (_itemCsvImportCodec is null)
        {
            return;
        }

        var import = new ItemImportViewModel(
            topic,
            node.Name,
            viewModel.ItemCsvImport,
            _itemCsvImportCodec);
        var window = new ItemImportWindow { DataContext = import };
        if (_settings is not null)
        {
            WindowGeometryRegistrar.Register(window, _settings, WindowLayoutKeys.ItemImport, window.MinWidth, window.MinHeight);
        }
        await window.ShowDialog(this);
        if (import.HasImportCompleted)
        {
            await viewModel.RefreshWorkspaceAfterImportAsync();
        }
    }

    private async void OnContextPrintifyImport(object? sender, RoutedEventArgs e)
    {
        if (!TrySelectContextTopic(sender, out var viewModel, out var node)
            || node.EntityKind != WorkspaceEntityKind.Niche
            || viewModel.PrintifyListingImportService is not { } service
            || viewModel.CreatePrintifyImportScope() is not { } scope)
        {
            return;
        }

        var import = new PrintifyListingImportViewModel(service, scope, node.EntityId);
        var window = new PrintifyListingImportWindow { DataContext = import };
        window.OpenStoreSetupRequested += (_, _) => viewModel.StoreManagement.OpenStoreEditorCommand.Execute(null);
        await window.ShowDialog(this);
        await viewModel.RefreshWorkspaceAfterImportAsync();
    }

    private bool TrySelectContextGroup(
        object? sender,
        out MainWindowViewModel viewModel,
        out WorkspaceTreeNodeViewModel node)
    {
        viewModel = DataContext as MainWindowViewModel ?? null!;
        node = sender is MenuItem { DataContext: WorkspaceTreeNodeViewModel candidate } ? candidate : null!;
        if (viewModel is null || node is null || node.EntityKind != FusionCanvas.Domain.Workspace.WorkspaceEntityKind.Group)
        {
            return false;
        }

        viewModel.WorkspaceTree.SelectNodeCommand.Execute(node);
        return true;
    }

    private bool TrySelectContextNode(
        object? sender,
        out MainWindowViewModel viewModel,
        out WorkspaceTreeNodeViewModel node)
    {
        viewModel = DataContext as MainWindowViewModel ?? null!;
        node = sender is MenuItem { DataContext: WorkspaceTreeNodeViewModel candidate } ? candidate : null!;
        if (viewModel is null || node is null || !node.HasContextActions)
        {
            return false;
        }

        viewModel.WorkspaceTree.SelectNodeCommand.Execute(node);
        return true;
    }

    private bool TrySelectContextTopic(
        object? sender,
        out MainWindowViewModel viewModel,
        out WorkspaceTreeNodeViewModel node)
    {
        viewModel = DataContext as MainWindowViewModel ?? null!;
        node = sender is MenuItem { DataContext: WorkspaceTreeNodeViewModel candidate } ? candidate : null!;
        if (viewModel is null || node is null || !node.IsTopic)
        {
            return false;
        }

        viewModel.WorkspaceTree.SelectNodeCommand.Execute(node);
        return true;
    }

    private void FocusVisibleTreeEditor()
    {
        PostToDispatcher(() =>
        {
            var editor = WorkspaceTreeControl
                .GetVisualDescendants()
                .OfType<TextBox>()
                .FirstOrDefault(textBox => textBox.IsVisible);
            if (editor is not null)
            {
                editor.Focus();
                editor.SelectAll();
            }
        }, DispatcherPriority.Input);
    }
}
