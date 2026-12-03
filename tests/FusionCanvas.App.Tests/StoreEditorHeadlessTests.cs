using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Automation;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AvaloniaVirtualDataGrid.Controls;
using AvaloniaVirtualDataGrid.Core;
using FusionCanvas.App.Settings;
using FusionCanvas.App.Stores;
using FusionCanvas.App.Commands;
using FusionCanvas.Domain.Workspace;
using FusionCanvas.Domain.Workflow;
using FusionCanvas.Domain.Items;
using FusionCanvas.Domain.Stores;
using FusionCanvas.Domain.Tags;
using FusionCanvas.Domain.Products;
using FusionCanvas.Application.Workspaces;
using FusionCanvas.Application.AI;
using FusionCanvas.Application.Stores;
using FusionCanvas.Application.Niches;
using FusionCanvas.Application.Tags;
using FusionCanvas.Application.Products;
using FusionCanvas.Application.Catalog.Compatibility;
using FusionCanvas.Application.Catalog;
using FusionCanvas.Application.Mockups;
using FusionCanvas.Application.Settings;
using FusionCanvas.Application.Stores.Printify;
using FusionCanvas.App.Views;
using FusionCanvas.App.Assets;
using FusionCanvas.Domain.Catalog;
using FusionCanvas.Domain.Mockups;
using FusionCanvas.Domain.Niches;
using FusionCanvas.App.Tests.TestSupport;
using FusionCanvas.App.Tests.TestSupport.Drivers;
using FusionCanvas.Integration.Files;

namespace FusionCanvas.App.Tests;

public class StoreEditorHeadlessTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 4, 12, 0, 0, TimeSpan.Zero);

    [AvaloniaFact]
    public void StoreDefaultArtworkContrast_IsBoundSavedAndReadOnlyForArchivedStore()
    {
        var storeId = Guid.NewGuid();
        var storeMetadata = FusionCanvas.Application.Stores.StoreArtworkSettingsCodec.SetDefaultArtworkContrast("{}", ArtworkContrast.LightOnDark);
        var store = new Store(storeId, "Contrast Store", null, false, Now, Now, storeMetadata);
        var window = CreateEditorWindow(customStore: store);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        var selector = Assert.Single(window.GetVisualDescendants().OfType<ComboBox>(), comboBox =>
            AutomationProperties.GetAutomationId(comboBox) == "StoreEditor.DefaultArtworkContrast");

        Assert.Equal(ArtworkContrast.LightOnDark, selector.SelectedValue);
        Assert.True(selector.IsEnabled);
        selector.SelectedValue = ArtworkContrast.DarkOnLight;
        Assert.Equal(ArtworkContrast.DarkOnLight, viewModel.DefaultArtworkContrast);
        Assert.True(viewModel.HasUnsavedChanges);
        window.Close();

        var archivedStore = store with { IsArchived = true };
        var archivedWindow = CreateEditorWindow(customStore: archivedStore);
        var archivedViewModel = (StoreManagementViewModel)archivedWindow.DataContext!;
        archivedViewModel.SelectStoreForEditing(Assert.Single(archivedViewModel.ArchivedStores));
        archivedWindow.UpdateLayout();
        var archivedSelector = Assert.Single(archivedWindow.GetVisualDescendants().OfType<ComboBox>(), comboBox =>
            AutomationProperties.GetAutomationId(comboBox) == "StoreEditor.DefaultArtworkContrast");

        Assert.Equal(ArtworkContrast.LightOnDark, archivedSelector.SelectedValue);
        Assert.False(archivedSelector.IsEnabled);
        archivedWindow.Close();
    }

    [AvaloniaFact]
    public void StoreEditorWindow_DetachesViewModelAndCatalogSubscriptionsOnRebindAndClose()
    {
        var window = CreateEditorWindow();
        var first = (StoreManagementViewModel)window.DataContext!;
        var firstCatalog = first.CatalogSetup!;
        var secondWindow = CreateEditorWindow(showWindow: false);
        var second = (StoreManagementViewModel)secondWindow.DataContext!;
        var secondCatalog = second.CatalogSetup!;
        secondWindow.DataContext = null;

        Assert.Equal(1, SubscriptionCount(first, nameof(StoreManagementViewModel.StoreNameFocusRequested)));
        Assert.Equal(1, SubscriptionCount(firstCatalog, nameof(CatalogSetupViewModel.OptionValueManagementRequested)));
        Assert.Equal(1, SubscriptionCount(firstCatalog.SellableVariantRows, "CollectionChanged"));
        Assert.Equal(2, SubscriptionCount(firstCatalog.MockupTemplateCards, "CollectionChanged"));
        Assert.Equal(3, SubscriptionCount(firstCatalog, nameof(CatalogSetupViewModel.PropertyChanged)));

        window.DataContext = second;

        Assert.Equal(0, SubscriptionCount(first, nameof(StoreManagementViewModel.StoreNameFocusRequested)));
        Assert.Equal(0, SubscriptionCount(firstCatalog, nameof(CatalogSetupViewModel.OptionValueManagementRequested)));
        Assert.Equal(0, SubscriptionCount(firstCatalog.SellableVariantRows, "CollectionChanged"));
        Assert.Equal(1, SubscriptionCount(firstCatalog.MockupTemplateCards, "CollectionChanged"));
        Assert.Equal(1, SubscriptionCount(firstCatalog, nameof(CatalogSetupViewModel.PropertyChanged)));
        Assert.Equal(0, SubscriptionCount(first.BlueprintOfferingCards, "CollectionChanged"));
        Assert.Equal(1, SubscriptionCount(second, nameof(StoreManagementViewModel.StoreNameFocusRequested)));
        Assert.Equal(1, SubscriptionCount(secondCatalog, nameof(CatalogSetupViewModel.OptionValueManagementRequested)));
        Assert.Equal(1, SubscriptionCount(secondCatalog.SellableVariantRows, "CollectionChanged"));
        Assert.Equal(2, SubscriptionCount(secondCatalog.MockupTemplateCards, "CollectionChanged"));
        Assert.Equal(3, SubscriptionCount(secondCatalog, nameof(CatalogSetupViewModel.PropertyChanged)));
        Assert.Equal(1, SubscriptionCount(second.BlueprintOfferingCards, "CollectionChanged"));

        window.Close();

        Assert.Equal(0, SubscriptionCount(second, nameof(StoreManagementViewModel.StoreNameFocusRequested)));
        Assert.Equal(0, SubscriptionCount(secondCatalog, nameof(CatalogSetupViewModel.OptionValueManagementRequested)));
        Assert.Equal(0, SubscriptionCount(secondCatalog.SellableVariantRows, "CollectionChanged"));
        Assert.Equal(1, SubscriptionCount(secondCatalog.MockupTemplateCards, "CollectionChanged"));
        Assert.Equal(1, SubscriptionCount(secondCatalog, nameof(CatalogSetupViewModel.PropertyChanged)));
        Assert.Equal(0, SubscriptionCount(second.BlueprintOfferingCards, "CollectionChanged"));
    }

    [AvaloniaFact]
    public async Task PrintifyImportPanelSupportsKeyboardCancelWithoutProviderImageControls()
    {
        var store = new Store(Guid.NewGuid(), "Printify Store", null, false, Now, Now, "{\"printifyShopId\":\"42\"}", null, FulfillmentStrategy.ShopifyPrintify);
        var window = CreateEditorWindow(includeNormalizedCatalog: false, customStore: store);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        var client = new HeadlessCatalogClient();
        viewModel.ConfigurePrintify(new HeadlessCredentialStore(), new HeadlessCredentialVerifier(), client);
        viewModel.SelectProductsTabCommand.Execute(null);
        window.UpdateLayout();

        var importButton = FindButton(window, "Import from Printify");
        Assert.NotNull(importButton);
        Assert.Equal("Catalog.ImportFromPrintify", AutomationProperties.GetAutomationId(importButton));

        importButton!.Command!.Execute(null);
        await WaitForAsync(() => viewModel.PrintifyCatalogImportSession is { IsBusy: false, HasBlueprints: true });
        window.UpdateLayout();

        var panel = window.FindControl<Border>("PrintifyImportPanel");
        Assert.NotNull(panel);
        Assert.True(IsEffectivelyVisible(panel!));
        Assert.NotNull(window.FindControl<VirtualDataGrid>("PrintifyBlueprintGrid"));
        Assert.Contains(panel!.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Gildan 64000");
        Assert.Contains(panel.GetVisualDescendants().OfType<TextBlock>(), text => text.Text?.Contains("Loading Spinner T-shirt | Minimal Tech Graphic", StringComparison.Ordinal) == true);
        Assert.Empty(panel!.GetVisualDescendants().OfType<Image>());
        panel.Focus();
        Assert.True(panel.IsFocused);

        HeadlessWindowExtensions.KeyPress(window, Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, string.Empty);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.False(viewModel.PrintifyCatalogImportSession!.IsOpen);
        Assert.Equal(0, client.SelectedCalls);
        window.Close();
    }

    [AvaloniaFact]
    public async Task PrintifyCatalogGridVirtualizesRowsAndPreservesAccessibleSelectionAcrossScrolling()
    {
        const string longBlueprintName = "Gildan 64000 extra long Blueprint name for accessibility";
        const string longProviderName = "SwiftPOD Provider with a deliberately long name";
        const string longProductTitle = "Loading Spinner T-shirt | Minimal Tech Graphic with a deliberately long shop product title";
        var blueprints = Enumerable.Range(0, 120)
            .Select(index => new PrintifyShopBlueprintSummary(68 + index, longBlueprintName, index == 0 ? 2 : 1,
                [new(9, longProviderName)], index == 0 ? [longProductTitle, "Second product using this Blueprint"] : [longProductTitle]))
            .ToArray();
        var store = new Store(Guid.NewGuid(), "Printify Store", null, false, Now, Now, "{\"printifyShopId\":\"42\"}", null, FulfillmentStrategy.ShopifyPrintify);
        var window = CreateEditorWindow(includeNormalizedCatalog: false, customStore: store);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        var client = new HeadlessCatalogClient { ShopBlueprints = blueprints };
        viewModel.ConfigurePrintify(new HeadlessCredentialStore(), new HeadlessCredentialVerifier(), client);
        viewModel.SelectProductsTabCommand.Execute(null);

        try
        {
            var importButton = FindButton(window, "Import from Printify");
            Assert.NotNull(importButton);
            importButton!.Command!.Execute(null);
            await WaitForAsync(() => viewModel.PrintifyCatalogImportSession is { IsBusy: false, Blueprints.Count: 120 });
            window.UpdateLayout();

            var session = viewModel.PrintifyCatalogImportSession!;
            var grid = window.FindControl<VirtualDataGrid>("PrintifyBlueprintGrid");
            Assert.NotNull(grid);
            Assert.Equal(4, grid!.Columns.Count);
            Assert.Equal(72, grid.RowHeight);
            Assert.Equal("None", grid.SelectionMode.ToString());
            Assert.Equal(new[] { 48d, 170d, 220d, 360d }, grid.Columns.Select(column => column.Width));
            Assert.All(grid.Columns, column =>
            {
                Assert.False(column.IsSortable);
                Assert.False(column.IsResizable);
            });

            await HeadlessUiWait.UntilAsync(
                () => grid.Template is not null && grid.GetVisualDescendants().OfType<VirtualDataRow>().Any(),
                "the Printify Blueprint grid realizes visible rows");
            var scroll = Assert.Single(grid.GetVisualDescendants().OfType<ScrollViewer>());
            Assert.Equal(ScrollBarVisibility.Auto, scroll.HorizontalScrollBarVisibility);
            var rows = grid.GetVisualDescendants().OfType<VirtualDataRow>().OrderBy(row => row.Index).ToArray();
            Assert.InRange(rows.Length, 2, 19);
            Assert.True(scroll.Extent.Height > scroll.Viewport.Height);
            Assert.True(rows.Length < session.Blueprints.Count);

            var firstRow = Assert.Single(rows, row => ((PrintifyCatalogImportItemViewModel)row.DataContext!).BlueprintId == 68);
            var firstCheckbox = Assert.Single(firstRow.Cells[0].GetVisualDescendants().OfType<CheckBox>());
            Assert.Equal(session.Blueprints[0].SelectionAccessibleName, AutomationProperties.GetName(firstCheckbox));
            Assert.Contains(longBlueprintName, AutomationProperties.GetName(firstCheckbox));
            Assert.Contains(longProviderName, AutomationProperties.GetName(firstCheckbox));
            Assert.Contains(longProductTitle, AutomationProperties.GetName(firstCheckbox));
            Assert.True(firstCheckbox.IsTabStop);
            var blueprintText = Assert.Single(firstRow.Cells[1].GetVisualDescendants().OfType<TextBlock>());
            var providerText = Assert.Single(firstRow.Cells[2].GetVisualDescendants().OfType<TextBlock>());
            var shopProductsText = Assert.Single(firstRow.Cells[3].GetVisualDescendants().OfType<TextBlock>());
            Assert.Equal(TextTrimming.CharacterEllipsis, blueprintText.TextTrimming);
            Assert.Equal(TextTrimming.CharacterEllipsis, providerText.TextTrimming);
            Assert.Equal(TextTrimming.CharacterEllipsis, shopProductsText.TextTrimming);
            Assert.Equal(longBlueprintName, ToolTip.GetTip(blueprintText)?.ToString());
            Assert.Equal(longBlueprintName, AutomationProperties.GetHelpText(blueprintText));
            Assert.Equal(longProviderName, ToolTip.GetTip(providerText)?.ToString());
            Assert.Equal(longProviderName, AutomationProperties.GetHelpText(providerText));
            Assert.Contains(longProductTitle, ToolTip.GetTip(shopProductsText)?.ToString());
            Assert.Contains(longProductTitle, AutomationProperties.GetHelpText(shopProductsText)?.ToString());

            Assert.True(firstCheckbox.Focus());
            window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            await HeadlessUiWait.UntilAsync(() => session.Blueprints[0].IsSelected, "keyboard input selects the first Blueprint checkbox");
            Assert.Empty(client.SelectedBlueprintIds);

            scroll.Offset = new Vector(0, 72 * 70);
            await HeadlessUiWait.UntilAsync(
                () => grid.GetVisualDescendants().OfType<VirtualDataRow>().Any(row => ((PrintifyCatalogImportItemViewModel)row.DataContext!).BlueprintId == 138),
                "a later Printify Blueprint is realized after scrolling");
            window.UpdateLayout();
            rows = grid.GetVisualDescendants().OfType<VirtualDataRow>().OrderBy(row => row.Index).ToArray();
            Assert.DoesNotContain(rows, row => ((PrintifyCatalogImportItemViewModel)row.DataContext!).BlueprintId == 68);
            var laterRow = Assert.Single(rows, row => ((PrintifyCatalogImportItemViewModel)row.DataContext!).BlueprintId == 138);
            var laterCheckbox = Assert.Single(laterRow.Cells[0].GetVisualDescendants().OfType<CheckBox>());
            ClickControl(window, laterCheckbox);
            await HeadlessUiWait.UntilAsync(() => session.Blueprints[70].IsSelected, "a later Blueprint checkbox selects its stable identity");
            Assert.Empty(client.SelectedBlueprintIds);

            scroll.ScrollToHome();
            await HeadlessUiWait.UntilAsync(
                () => grid.GetVisualDescendants().OfType<VirtualDataRow>().Any(row => ((PrintifyCatalogImportItemViewModel)row.DataContext!).BlueprintId == 68),
                "the first Printify Blueprint is realized after scrolling back");
            window.UpdateLayout();
            firstRow = Assert.Single(grid.GetVisualDescendants().OfType<VirtualDataRow>(), row => ((PrintifyCatalogImportItemViewModel)row.DataContext!).BlueprintId == 68);
            firstCheckbox = Assert.Single(firstRow.Cells[0].GetVisualDescendants().OfType<CheckBox>());
            Assert.True(firstCheckbox.IsChecked);
            Assert.True(session.Blueprints[70].IsSelected);
            Assert.Empty(client.SelectedBlueprintIds);

            var confirm = FindButton(window, "Load selected");
            Assert.NotNull(confirm);
            confirm!.Command!.Execute(confirm.CommandParameter);
            await WaitForAsync(() => !session.IsOpen && client.SelectedBlueprintIds.Count > 0);

            Assert.Equal(new[] { 68, 138 }, client.SelectedBlueprintIds);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task PrintifyImportRefreshesBlueprintListAfterConfirmation()
    {
        var store = new Store(Guid.NewGuid(), "Printify Store", null, false, Now, Now, "{\"printifyShopId\":\"42\"}", null, FulfillmentStrategy.ShopifyPrintify);
        var window = CreateEditorWindow(includeNormalizedCatalog: false, customStore: store);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        var client = new HeadlessCatalogClient();
        viewModel.ConfigurePrintify(new HeadlessCredentialStore(), new HeadlessCredentialVerifier(), client);
        viewModel.SelectProductsTabCommand.Execute(null);

        var importButton = FindButton(window, "Import from Printify");
        Assert.NotNull(importButton);
        importButton!.Command!.Execute(null);
        await WaitForAsync(() => viewModel.PrintifyCatalogImportSession is { IsBusy: false, HasBlueprints: true });
        window.UpdateLayout();

        var choice = window.GetVisualDescendants().OfType<CheckBox>()
            .Single(control => AutomationProperties.GetAutomationId(control) == "Catalog.PrintifyBlueprintChoice");
        choice.IsChecked = true;
        var loadSelected = FindButton(window, "Load selected");
        Assert.NotNull(loadSelected);
        loadSelected!.Command!.Execute(null);

        await WaitForAsync(() => !viewModel.PrintifyCatalogImportSession!.IsOpen && viewModel.HasProducts);
        Assert.Contains(viewModel.Products, product => product.Name == "Gildan 64000");
        window.Close();
    }

    [AvaloniaFact]
    public void ProductsTabButton_SelectsProductsTabAndShowsPanel()
    {
        var window = CreateEditorWindow();

        var button = FindButton(window, "Catalog & mockups");
        Assert.NotNull(button);

        button!.Command!.Execute(button.CommandParameter);
        window.UpdateLayout();
        window.UpdateLayout();

        var viewModel = (StoreManagementViewModel)window.DataContext!;
        Assert.True(viewModel.IsProductsTabSelected);

        var newProductButton = FindButton(window, "New Blueprint");
        Assert.NotNull(newProductButton);
        Assert.True(newProductButton!.IsVisible);

        window.Close();
    }

    [AvaloniaFact]
    public void BlueprintDetailContext_UsesTheTabContentInset()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;

        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        window.UpdateLayout();

        var tabContent = window.GetVisualDescendants().OfType<Border>()
            .Single(border => AutomationProperties.GetAutomationId(border) == "StoreEditor.TabContent");
        var context = window.GetVisualDescendants().OfType<StackPanel>()
            .Single(panel => AutomationProperties.GetAutomationId(panel) == "Catalog.BlueprintDetailContext");
        var backButton = window.GetVisualDescendants().OfType<Button>()
            .Single(button => IsEffectivelyVisible(button) &&
                string.Equals(button.Content as string, "‹  Back to Blueprints", StringComparison.Ordinal));
        var backOrigin = backButton.TranslatePoint(new Point(0, 0), tabContent);

        Assert.Equal(24, context.Margin.Left);
        Assert.True(backOrigin is { } point && point.X >= context.Margin.Left,
            "The Blueprint detail context must share a positive inset from the active tab content boundary.");

        window.Close();
    }

    [AvaloniaFact]
    public void StoreEditorTabs_KeepContentInsetFromTheSharedBoundary()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        var tabContent = window.GetVisualDescendants().OfType<Border>()
            .Single(border => AutomationProperties.GetAutomationId(border) == "StoreEditor.TabContent");

        Assert.True(tabContent.Padding.Left > 0);
        Assert.Equal(tabContent.Padding.Left, tabContent.Padding.Top);
        Assert.Equal(tabContent.Padding.Left, tabContent.Padding.Right);
        Assert.Equal(tabContent.Padding.Left, tabContent.Padding.Bottom);

        var tabs = new (string Name, Action<object?> Select, string? FirstButton, string? FirstTextBoxId)[]
        {
            ("Basic info", viewModel.SelectBasicInfoTabCommand.Execute, null, "StoreEditor.Name"),
            ("Niches", viewModel.SelectNichesTabCommand.Execute, "New niche", null),
            ("Tags", viewModel.SelectTagsTabCommand.Execute, "New tag", null),
            ("Catalog & mockups", viewModel.SelectProductsTabCommand.Execute, "New Blueprint", null)
        };

        foreach (var tab in tabs)
        {
            tab.Select(null);
            window.UpdateLayout();
            Control? firstContent = tab.FirstButton is not null
                ? FindButton(window, tab.FirstButton)
                : window.GetVisualDescendants().OfType<TextBox>()
                    .SingleOrDefault(textBox => AutomationProperties.GetAutomationId(textBox) == tab.FirstTextBoxId);
            Assert.NotNull(firstContent);
            Assert.True(IsEffectivelyVisible(firstContent!));
            var origin = firstContent!.TranslatePoint(new Point(0, 0), tabContent);
            Assert.True(origin is { } point && point.X >= tabContent.Padding.Left && point.Y >= tabContent.Padding.Top,
                $"The {tab.Name} tab must keep its first content row inside the shared tab-content inset.");
        }

        window.Close();
    }

    [AvaloniaFact]
    public void OfferingContext_SeparatesTabNavigationContextHeaderAndActiveContent()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;

        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.BackToOfferingOverviewCommand.Execute(null);
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();
        window.UpdateLayout();

        var tabNavigation = window.GetVisualDescendants().OfType<Border>()
            .Single(border => AutomationProperties.GetAutomationId(border) == "StoreEditor.TabNavigation");
        var tabContent = window.GetVisualDescendants().OfType<Border>()
            .Single(border => AutomationProperties.GetAutomationId(border) == "StoreEditor.TabContent");
        var contextHeader = window.GetVisualDescendants().OfType<Border>()
            .Single(border => AutomationProperties.GetAutomationId(border) == "Catalog.ContextHeader");
        var backButton = window.GetVisualDescendants().OfType<Button>()
            .Single(button => IsEffectivelyVisible(button) &&
                string.Equals(button.Content as string, "‹  Back to Offering overview", StringComparison.Ordinal));

        Assert.True(IsEffectivelyVisible(tabNavigation));
        Assert.True(IsEffectivelyVisible(tabContent));
        Assert.True(IsEffectivelyVisible(contextHeader));
        Assert.True(tabContent.Bounds.Top > tabNavigation.Bounds.Bottom,
            "The active tab content must be visually separated from the tab navigation band.");
        Assert.Contains(backButton, contextHeader.GetVisualDescendants());

        window.Close();
    }

    [AvaloniaFact]
    public async Task TagDeleteButtonWaitsForImpactCountAndShowsUnknownAfterLookupFailure()
    {
        var storeId = Guid.NewGuid();
        var store = new Store(storeId, "Studio", null, false, Now, Now, "{}");
        var tag = new Tag(Guid.NewGuid(), storeId, "Evergreen", null, false, Now, Now, "{}", null);
        var snapshot = new WorkspaceSnapshot([store], [], [], [], [], [], [tag], [], []);
        var repository = new GatedFailingWorkspaceRepository(snapshot);
        var viewModel = new StoreManagementViewModel(
            new StoreManagementService(repository, new FusionCanvas.Integration.Stores.StoreContextMapper()),
            nicheService: null,
            new TagManagementService(repository));
        await viewModel.LoadAsync(TestContext.Current.CancellationToken);
        var window = new StoreEditorWindow { DataContext = viewModel };
        window.Show();
        window.UpdateLayout();

        try
        {
            viewModel.OpenTagsTabCommand.Execute(null);
            viewModel.EditTagCommand.Execute(viewModel.EditorActiveTags.Single());
            repository.FailNextLoadAfterGate();
            viewModel.RequestDeleteSelectedTagCommand.Execute(null);

            await repository.LoadStarted.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            window.UpdateLayout();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            var deleteButton = FindButton(window, "Delete permanently")!;
            Assert.False(deleteButton.IsEnabled);
            Assert.Contains("Checking", viewModel.TagDeleteWarningMessage, StringComparison.OrdinalIgnoreCase);

            repository.ReleaseBlockedLoad();
            await WaitForAsync(() => viewModel.ErrorMessage is not null);
            window.UpdateLayout();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            Assert.Contains("unknown", viewModel.TagDeleteWarningMessage, StringComparison.OrdinalIgnoreCase);
            Assert.True(deleteButton.IsEnabled);
            Assert.Contains("Injected tag impact-count read failure", viewModel.ErrorMessage, StringComparison.Ordinal);
            Assert.Contains(
                window.GetVisualDescendants().OfType<TextBlock>(),
                text => string.Equals(text.Text, viewModel.TagDeleteWarningMessage, StringComparison.Ordinal));
        }
        finally
        {
            repository.ReleaseBlockedLoad();
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task NichePopulationButton_IsPlacedBesideNameAndAppliesDraftSuggestions()
    {
        var store = new Store(Guid.NewGuid(), "North Star", null, false, Now, Now, "{}");
        var niche = new Niche(Guid.NewGuid(), store.Id, "Coffee", null, false, Now, Now, "{}");
        var population = new HeadlessNichePopulationService
        {
            Result = NichePopulationResult.Success(new Dictionary<NichePopulationField, string>
            {
                [NichePopulationField.Description] = "A reviewed coffee niche"
            })
        };
        var window = CreateEditorWindow(customStore: store, customNiche: niche, nichePopulationService: population);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.OpenNichesTabCommand.Execute(null);
        await viewModel.RefreshNichePopulationAvailabilityAsync(TestContext.Current.CancellationToken);
        window.UpdateLayout();

        var name = window.GetVisualDescendants().OfType<TextBox>()
            .Single(textBox => textBox.PlaceholderText == "Niche name");
        var populate = Assert.IsType<Button>(window.GetVisualDescendants().OfType<Button>()
            .Single(button => AutomationProperties.GetAutomationId(button) == "StoreEditor.PopulateNiche"));

        Assert.True(populate.IsEnabled);
        Assert.Equal("Populate niche fields", AutomationProperties.GetName(populate));
        Assert.Same(name.Parent, populate.Parent);
        Assert.True(populate.Bounds.Left > name.Bounds.Left);
        Assert.Same(viewModel.PopulateNicheCommand, populate.Command);

        populate.Command!.Execute(null);
        await WaitForAsync(() => !viewModel.IsNichePopulationBusy);
        Assert.Equal("A reviewed coffee niche", viewModel.NicheDescription);
        Assert.True(viewModel.HasUnsavedNicheChanges);

        Assert.False(viewModel.TryCloseStoreEditor());
        Assert.True(viewModel.DiscardChangesPromptVisible);
        viewModel.KeepEditingCommand.Execute(null);
        Assert.Equal("A reviewed coffee niche", viewModel.NicheDescription);
        window.Close();
    }

    [AvaloniaFact]
    public void ProductsPanel_HasNewProductActionForActiveStore()
    {
        var window = CreateEditorWindow();

        var viewModel = (StoreManagementViewModel)window.DataContext!;
        window.UpdateLayout();
        window.UpdateLayout();

        viewModel.SelectProductsTabCommand.Execute(null);
        window.UpdateLayout();
        window.UpdateLayout();

        var newProductButton = FindButton(window, "New Blueprint");
        Assert.NotNull(newProductButton);
        Assert.True(newProductButton!.IsEnabled);

        window.Close();
    }

    [AvaloniaFact]
    public async Task VariantManagement_GridArchiveActionPreservesBlockedDependencyFeedbackByPointerAndKeyboard()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();
        var grid = window.FindControl<VirtualDataGrid>("SellableVariantGrid")!;
        grid.GetVisualAncestors().OfType<ScrollViewer>().FirstOrDefault()?.ScrollToEnd();
        window.UpdateLayout();

        var archive = window.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => IsEffectivelyVisible(button) && button.Classes.Contains("sellableVariantArchive"));

        Assert.Same(Assert.Single(viewModel.CatalogSetup!.SellableVariantRows), archive.CommandParameter);
        Assert.Null(archive.Command);
        Assert.True(archive.Bounds.Width > 0 && archive.Bounds.Height > 0);
        var pointerPosition = archive.TranslatePoint(new Point(archive.Bounds.Width / 2, archive.Bounds.Height / 2), window);
        Assert.NotNull(pointerPosition);
        HeadlessWindowExtensions.MouseDown(window, pointerPosition!.Value, MouseButton.Left, RawInputModifiers.None);
        HeadlessWindowExtensions.MouseUp(window, pointerPosition.Value, MouseButton.Left, RawInputModifiers.None);
        await WaitForAsync(() => !viewModel.CatalogSetup.IsBusy);

        Assert.Contains("Placeholder", viewModel.CatalogSetup.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Front", viewModel.CatalogSetup.ErrorMessage, StringComparison.OrdinalIgnoreCase);

        archive.Focus();
        Assert.True(archive.IsFocused);
        HeadlessWindowExtensions.KeyPress(window, Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, string.Empty);
        await WaitForAsync(() => !viewModel.CatalogSetup.IsBusy);
        Assert.Contains("Placeholder", viewModel.CatalogSetup.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        window.Close();
    }

    [AvaloniaFact]
    public async Task VariantManagement_GridAlignsSemanticValuesAndVirtualizesTheActiveRows()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        var catalog = viewModel.CatalogSetup!;
        var first = Assert.Single(catalog.SellableVariantRows);
        catalog.SellableVariantRows[0] = first with
        {
            Name = "Black variant with an exceptionally long provider-facing name",
            Color = "Blackened blue with an exceptionally long catalog color value",
            Size = "Extra extra large",
            Other = "Tall with an additional long custom option value"
        };
        var rowsToAdd = Enumerable.Range(1, 40)
            .Select(index => new SellableVariantRowViewModel(Guid.NewGuid(), $"Variant {index:D2}", "Blue", "M", null, false))
            .ToArray();
        foreach (var row in rowsToAdd)
        {
            catalog.SellableVariantRows.Add(row);
        }

        window.UpdateLayout();
        var grid = window.FindControl<VirtualDataGrid>("SellableVariantGrid")!;
        grid.GetVisualAncestors().OfType<ScrollViewer>().FirstOrDefault()?.ScrollToEnd();
        window.UpdateLayout();
        var provider = Assert.IsType<InMemoryDataProvider<SellableVariantRowViewModel>>(grid.ItemsSource);
        Assert.Equal(41, provider.Count);
        await HeadlessUiWait.UntilAsync(
            () => grid.GetVisualDescendants().OfType<VirtualDataRow>().Any(),
            "Sellable Variant grid realizes its active rows");
        window.UpdateLayout();

        var realizedRows = grid.GetVisualDescendants().OfType<VirtualDataRow>().ToArray();
        Assert.InRange(realizedRows.Length, 1, provider.Count - 1);
        Assert.All(realizedRows, row => Assert.Equal(32, row.Bounds.Height));
        Assert.Equal(5, realizedRows[0].Cells.Count);
        var visibleHeadings = grid.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text).ToHashSet(StringComparer.Ordinal);
        Assert.All(new[] { "Name", "Color", "Size", "Other", "Action" }, heading => Assert.Contains(heading, visibleHeadings));
        var firstGridRow = realizedRows.Single(row => ReferenceEquals(row.DataContext, catalog.SellableVariantRows[0]));
        var name = firstGridRow.Cells[0].GetVisualDescendants().OfType<TextBlock>().Single();
        var color = firstGridRow.Cells[1].GetVisualDescendants().OfType<TextBlock>().Single();
        var size = firstGridRow.Cells[2].GetVisualDescendants().OfType<TextBlock>().Single();
        var other = firstGridRow.Cells[3].GetVisualDescendants().OfType<TextBlock>().Single();
        Assert.Equal("Black variant with an exceptionally long provider-facing name", name.Text);
        Assert.Equal("Blackened blue with an exceptionally long catalog color value", color.Text);
        Assert.Equal("Extra extra large", size.Text);
        Assert.Equal("Tall with an additional long custom option value", other.Text);
        Assert.All([name, color, size, other], text => Assert.Equal(TextTrimming.CharacterEllipsis, text.TextTrimming));
        Assert.All([name, color, size, other], text => Assert.Equal(text.Text, ToolTip.GetTip(text)));
        Assert.All([name, color, size, other], text => Assert.Equal(text.Text, AutomationProperties.GetHelpText(text)));
        Assert.Equal(catalog.SellableVariantRows.Select(row => row.Name), provider.Select(row => row.Name));
        Assert.All(provider, row => Assert.False(row.IsArchived));

        var scrollViewer = Assert.Single(grid.GetVisualDescendants().OfType<ScrollViewer>());
        scrollViewer.ScrollToEnd();
        window.UpdateLayout();
        await HeadlessUiWait.UntilAsync(
            () => grid.GetVisualDescendants().OfType<VirtualDataRow>().Any(row => ReferenceEquals(row.DataContext, rowsToAdd[^1])),
            "scrolling reaches the last active Variant row");

        catalog.SellableVariantRows.RemoveAt(0);
        Assert.Equal(40, provider.Count);
        var replacementWindow = CreateEditorWindow(showWindow: false);
        var replacementViewModel = replacementWindow.DataContext;
        replacementWindow.DataContext = null;
        window.DataContext = replacementViewModel;
        Assert.Empty(provider);
        replacementWindow.Close();
        window.Close();
    }

    [AvaloniaFact]
    public async Task VariantManagement_GridRefreshesAfterSuccessfulArchive()
    {
        var window = CreateEditorWindow(
            includeNormalizedCatalog: true,
            useFixedProviderOffering: true,
            includeOfferingOptions: true,
            includeOfferingDependents: false);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        var grid = window.FindControl<VirtualDataGrid>("SellableVariantGrid")!;
        grid.GetVisualAncestors().OfType<ScrollViewer>().FirstOrDefault()?.ScrollToEnd();
        window.UpdateLayout();
        var catalog = viewModel.CatalogSetup!;
        var provider = Assert.IsType<InMemoryDataProvider<SellableVariantRowViewModel>>(grid.ItemsSource);
        var archive = grid.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("sellableVariantArchive"));
        catalog.ArchiveVariantCommand.Execute(archive.CommandParameter);
        await HeadlessUiWait.UntilAsync(() => !catalog.IsBusy && catalog.AvailableVariantCount == 0, "successful Variant archive refreshes the active count");
        window.UpdateLayout();

        Assert.Empty(catalog.SellableVariantRows);
        Assert.Empty(provider);
        Assert.Empty(grid.GetVisualDescendants().OfType<VirtualDataRow>());
        Assert.False(catalog.HasError, catalog.ErrorMessage);
        window.Close();
    }

    [AvaloniaFact]
    public async Task OfferingManagement_DisclosesArchiveCascadeAndCanCancel()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        window.UpdateLayout();

        var archive = FindButton(window, "Archive Blueprint Offering");
        Assert.NotNull(archive);
        Assert.Same(viewModel.CatalogSetup!.RequestArchiveOfferingCommand, archive!.Command);

        archive.Command!.Execute(archive.CommandParameter);
        await WaitForAsync(() => viewModel.CatalogSetup.IsArchiveOfferingConfirmationVisible);
        window.UpdateLayout();

        Assert.Contains(
            window.GetVisualDescendants().OfType<TextBlock>(),
            textBlock => IsEffectivelyVisible(textBlock) && (textBlock.Text?.Contains("Variant", StringComparison.OrdinalIgnoreCase) ?? false));

        var cancel = FindButton(window, "Cancel");
        Assert.NotNull(cancel);
        cancel!.Command!.Execute(cancel.CommandParameter);
        Assert.False(viewModel.CatalogSetup.IsArchiveOfferingConfirmationVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void OfferingBasics_ActionButtonsShareHorizontalRow()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        window.UpdateLayout();

        var save = FindButton(window, "Save Blueprint Offering");
        var archive = FindButton(window, "Archive Blueprint Offering");
        Assert.NotNull(save);
        Assert.NotNull(archive);

        var actionRow = Assert.IsType<StackPanel>(save!.Parent);
        Assert.Same(actionRow, archive!.Parent);
        Assert.Equal(Orientation.Horizontal, actionRow.Orientation);
        Assert.Equal(save.Bounds.Top, archive.Bounds.Top, 0.5);
        Assert.True(archive.Bounds.Left > save.Bounds.Right);

        window.Close();
    }

    [AvaloniaFact]
    public void ProductsPanel_DisclosesProductAndOfferingActionsByLevel()
    {
        var window = CreateEditorWindow();
        var viewModel = (StoreManagementViewModel)window.DataContext!;

        viewModel.SelectProductsTabCommand.Execute(null);
        window.UpdateLayout();
        Assert.True(viewModel.IsCatalogOverview);
        Assert.NotNull(FindButton(window, "New Blueprint"));
        Assert.Null(FindButton(window, "Add Blueprint Offering"));

        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        window.UpdateLayout();
        Assert.True(viewModel.IsProductDetail);
        Assert.NotNull(FindButton(window, "Add Blueprint Offering"));
        Assert.Null(FindButton(window, "Add Provider-Network Offering"));
        Assert.DoesNotContain(
            window.GetVisualDescendants().OfType<ComboBox>(),
            comboBox => IsEffectivelyVisible(comboBox) && comboBox.PlaceholderText == "Select Blueprint");
        Assert.DoesNotContain(
            window.GetVisualDescendants().OfType<TextBox>(),
            textBox => IsEffectivelyVisible(textBox) && textBox.PlaceholderText?.StartsWith("Provider Network code", StringComparison.Ordinal) == true);
        var blueprintDetailText = string.Join(" ", window.GetVisualDescendants().OfType<TextBlock>()
            .Where(IsEffectivelyVisible)
            .Select(block => block.Text));
        Assert.DoesNotContain("Normalized catalog setup", blueprintDetailText, StringComparison.Ordinal);
        Assert.Null(FindButton(window, "Add Variant"));

        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        window.UpdateLayout();
        Assert.True(viewModel.IsOfferingDetail);
        Assert.NotNull(FindButton(window, "Manage Variants"));
        Assert.NotNull(FindButton(window, "Manage Design Areas"));
        Assert.NotNull(FindButton(window, "Manage Mockup Templates"));
        Assert.Null(FindButton(window, "Add Variant"));

        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();
        Assert.True(viewModel.IsVariantManagement);
        Assert.NotNull(FindButton(window, "Add Variant"));
        Assert.Null(FindButton(window, "Add Placeholder"));

        window.Close();
    }

    [AvaloniaFact]
    public void NewBlueprintEditor_EnablesSaveAction()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: false);
        var viewModel = (StoreManagementViewModel)window.DataContext!;

        viewModel.SelectProductsTabCommand.Execute(null);
        window.UpdateLayout();
        FindButton(window, "New Blueprint")!.Command!.Execute(null);
        window.UpdateLayout();

        var saveButton = FindButton(window, "Save Blueprint");
        Assert.NotNull(saveButton);
        Assert.True(viewModel.CanSaveSelectedProduct);
        Assert.True(saveButton!.IsEnabled);

        window.Close();
    }

    [AvaloniaFact]
    public void EditingBlueprintName_EnablesSaveActionImmediately()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: false);
        var viewModel = (StoreManagementViewModel)window.DataContext!;

        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.IsBlueprintBasicsExpanded = true;
        window.UpdateLayout();

        var saveButton = FindButton(window, "Save Blueprint");
        Assert.NotNull(saveButton);
        Assert.False(saveButton!.IsEnabled);

        var nameTextBox = window.FindControl<TextBox>("ProductNameTextBox");
        Assert.NotNull(nameTextBox);
        nameTextBox!.Text = "Updated blueprint";
        window.UpdateLayout();

        Assert.True(viewModel.CanSaveSelectedProduct);
        Assert.True(saveButton.IsEnabled);

        window.Close();
    }

    [AvaloniaFact]
    public async Task BlueprintNameJourney_UsesRenderedInputAndSaveAction()
    {
        // Arrange the existing blueprint; the user boundary starts at the rendered editor.
        var window = CreateEditorWindow(includeNormalizedCatalog: false);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.IsBlueprintBasicsExpanded = true;
        window.UpdateLayout();

        var driver = new StoreEditorDriver(window);
        Assert.False(driver.SaveBlueprint.IsEnabled);

        // User actions traverse the rendered text input and enabled Save control.
        driver.TypeBlueprintName("Updated blueprint through the UI");
        await HeadlessUiWait.UntilAsync(() => driver.SaveBlueprint.IsEnabled, "Blueprint Save action becomes enabled");
        driver.SaveBlueprintChanges();
        await HeadlessUiWait.UntilAsync(() => !driver.SaveBlueprint.IsEnabled, "Blueprint Save action completes");

        Assert.Equal("Updated blueprint through the UI", viewModel.SelectedProduct!.Name);
        window.Close();
    }

    [AvaloniaFact]
    public async Task SavingBlueprint_AllowsImmediateReturnToBlueprintList()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.IsBlueprintBasicsExpanded = true;
        window.UpdateLayout();

        var driver = new StoreEditorDriver(window);
        driver.TypeBlueprintName("Saved blueprint");
        await HeadlessUiWait.UntilAsync(() => driver.SaveBlueprint.IsEnabled, "Blueprint Save action becomes enabled");
        driver.SaveBlueprintChanges();
        await HeadlessUiWait.UntilAsync(() => !driver.SaveBlueprint.IsEnabled, "Blueprint Save action completes");

        Assert.False(viewModel.HasAnyCatalogUnsavedChanges);
        viewModel.BackToProductsCommand.Execute(null);

        Assert.True(viewModel.IsCatalogOverview);
        Assert.False(viewModel.DiscardChangesPromptVisible);
        window.Close();
    }

    [AvaloniaFact]
    public async Task SavingBlueprint_DoesNotPromptWhenNavigatingImmediately()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.IsBlueprintBasicsExpanded = true;
        window.UpdateLayout();

        var driver = new StoreEditorDriver(window);
        driver.TypeBlueprintName("Saved immediately");
        await HeadlessUiWait.UntilAsync(() => driver.SaveBlueprint.IsEnabled, "Blueprint Save action becomes enabled");
        driver.SaveBlueprintChanges();
        viewModel.BackToProductsCommand.Execute(null);
        await HeadlessUiWait.UntilAsync(() => !viewModel.HasAnyCatalogUnsavedChanges, "Blueprint save completes");

        Assert.True(viewModel.IsCatalogOverview);
        Assert.False(viewModel.DiscardChangesPromptVisible);
        window.Close();
    }

    [AvaloniaFact]
    public async Task BlueprintNameJourney_ReopensFromDisposableSqlite()
    {
        using var workspace = new DisposableHeadlessWorkspace();
        var store = new Store(Guid.NewGuid(), "Persistent Store", null, false, Now, Now, "{}");
        var repository = workspace.CreateRepository();
        await repository.SaveAsync(Snapshot(store, includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true), TestContext.Current.CancellationToken);

        static StoreManagementViewModel Compose(IWorkspaceRepository repo) => new(
            new StoreManagementService(repo, new FusionCanvas.Integration.Stores.StoreContextMapper()),
            new NicheManagementService(repo),
            new TagManagementService(repo),
            new LegacyCatalogCompatibilityService(repo),
            new CatalogSetupService(repo),
            new MockupTemplateSetupService(repo),
            new OfferingManagementService(repo),
            null);

        var first = Compose(repository);
        await first.LoadAsync(TestContext.Current.CancellationToken);
        first.OpenStoreEditorCommand.Execute(null);
        var window = new StoreEditorWindow { DataContext = first };
        window.Show();
        window.UpdateLayout();
        first.SelectProductsTabCommand.Execute(null);
        first.OpenProductDetailCommand.Execute(Assert.Single(first.Products));
        first.IsBlueprintBasicsExpanded = true;
        window.UpdateLayout();
        var driver = new StoreEditorDriver(window);
        driver.TypeBlueprintName("Persisted blueprint name");
        await HeadlessUiWait.UntilAsync(() => driver.SaveBlueprint.IsEnabled, "persistent Blueprint Save action");
        driver.SaveBlueprintChanges();
        await HeadlessUiWait.UntilAsync(() => !driver.SaveBlueprint.IsEnabled, "persistent Blueprint save completes");
        window.Close();

        var second = Compose(repository);
        await second.LoadAsync(TestContext.Current.CancellationToken);
        second.OpenStoreEditorCommand.Execute(null);
        var reopened = new StoreEditorWindow { DataContext = second };
        reopened.Show();
        second.SelectProductsTabCommand.Execute(null);
        second.OpenProductDetailCommand.Execute(Assert.Single(second.Products));
        second.IsBlueprintBasicsExpanded = true;
        reopened.UpdateLayout();
        var reopenedDriver = new StoreEditorDriver(reopened);
        Assert.Equal("Persisted blueprint name", reopenedDriver.BlueprintName.Text);
        Assert.False(reopenedDriver.SaveBlueprint.IsEnabled);
        reopened.Close();
    }

    [AvaloniaFact]
    public void OfferingAndFocusedEditorsPreserveApprovedBroadComposition()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        window.UpdateLayout();

        AssertEffectivelyVisible(window, "Catalog.OfferingBasics");
        var setup = AssertEffectivelyVisible(window, "Catalog.OfferingSetup");
        AssertEffectivelyVisible(window, "Catalog.OfferingProvider");
        var readiness = AssertEffectivelyVisible(window, "Catalog.OfferingReadiness");
        var readinessSummary = readiness.GetVisualDescendants().OfType<TextBlock>()
            .Single(block => AutomationProperties.GetAutomationId(block) == "Catalog.OfferingReadinessSummary");
        Assert.Equal("Offering setup readiness", AutomationProperties.GetName(readinessSummary));
        Assert.Contains(readiness.GetVisualDescendants().OfType<ItemsControl>(),
            control => AutomationProperties.GetAutomationId(control) == "Catalog.OfferingReadinessGuidance");
        Assert.Contains(readiness.GetVisualDescendants().OfType<TextBlock>(),
            block => block.Text?.Contains("Catalog setup", StringComparison.Ordinal) == true ||
                     block.Text?.Contains("Mockup Template", StringComparison.Ordinal) == true);
        var guidance = readiness.GetVisualDescendants()
            .OfType<ItemsControl>()
            .Single(control => AutomationProperties.GetAutomationId(control) == "Catalog.OfferingReadinessGuidance");
        Assert.Equal("Offering readiness guidance", AutomationProperties.GetName(guidance));
        var nextStep = readiness.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => AutomationProperties.GetAutomationId(button) == "Catalog.OpenNextOfferingReadinessStep");
        Assert.Equal("Open next offering setup step", AutomationProperties.GetName(nextStep));
        var setupPanel = setup.GetVisualAncestors().OfType<Border>()
            .Single(border => border.Classes.Contains("panel"));
        Assert.Equal(12, setupPanel.Padding.Left);
        Assert.Equal(12, setupPanel.Padding.Right);

        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();
        var available = AssertEffectivelyVisible(window, "Catalog.VariantAvailableChoices");
        var sellable = AssertEffectivelyVisible(window, "Catalog.VariantSellableVariants");
        Assert.True(available.Bounds.Top <= sellable.Bounds.Top,
            "Available choices should be presented before sellable variants.");
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<ToggleButton>(), toggle =>
            IsEffectivelyVisible(toggle) && string.Equals(toggle.Content as string, "Options & Values", StringComparison.Ordinal));
        var variantText = string.Join(" ", window.GetVisualDescendants().OfType<TextBlock>()
            .Where(IsEffectivelyVisible).Select(block => block.Text));
        Assert.Contains("Color", variantText, StringComparison.Ordinal);
        Assert.Contains("Size", variantText, StringComparison.Ordinal);
        Assert.NotNull(FindButton(window, "Manage values"));

        viewModel.BackToOfferingOverviewCommand.Execute(null);
        viewModel.OpenDesignAreaManagementCommand.Execute(null);
        window.UpdateLayout();
        AssertEffectivelyVisible(window, "Catalog.DesignAreaList");
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<Control>(), control =>
            AutomationProperties.GetAutomationId(control) == "Catalog.DesignAreaEditor");

        viewModel.BackToOfferingOverviewCommand.Execute(null);
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();
        AssertEffectivelyVisible(window, "Catalog.MockupTemplateList");
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<Control>(),
            control => AutomationProperties.GetAutomationId(control) == "Catalog.MockupTemplateEditor");
        Assert.Empty(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());

        window.Close();
    }

    [AvaloniaFact]
    public void OfferingReadinessActionOpensTheFirstRequiredSetupEditor()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: false);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        window.UpdateLayout();

        Assert.Contains(viewModel.CatalogSetup!.OfferingReadinessIssues,
            issue => issue.Kind == OfferingReadinessIssueKind.MissingVariants);

        viewModel.OpenNextOfferingReadinessStepCommand.Execute(null);

        Assert.True(viewModel.IsVariantManagement);
        window.Close();
    }

    [AvaloniaFact]
    public void OfferingDescriptionFields_AreMultilineAndTaller()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        window.UpdateLayout();

        var existingDescription = Assert.IsType<TextBox>(window.GetVisualDescendants()
            .Single(control => AutomationProperties.GetAutomationId(control) == "Catalog.OfferingDescription"));
        Assert.True(IsEffectivelyVisible(existingDescription));
        Assert.True(existingDescription.AcceptsReturn);
        Assert.Equal(96, existingDescription.MinHeight);

        window.Close();

        var newWindow = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var newViewModel = (StoreManagementViewModel)newWindow.DataContext!;
        newViewModel.SelectProductsTabCommand.Execute(null);
        newViewModel.OpenProductDetailCommand.Execute(Assert.Single(newViewModel.Products));
        newViewModel.StartCreateOfferingCommand.Execute(null);
        newWindow.UpdateLayout();

        var newDescription = Assert.IsType<TextBox>(newWindow.GetVisualDescendants()
            .Single(control => AutomationProperties.GetAutomationId(control) == "Catalog.NewOfferingDescription"));
        Assert.True(IsEffectivelyVisible(newDescription));
        Assert.True(newDescription.AcceptsReturn);
        Assert.Equal(96, newDescription.MinHeight);

        newWindow.Close();
    }

    [AvaloniaFact]
    public void OfferingSetupRows_ShareAlignedCountAndActionColumns()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        window.UpdateLayout();

        var manageVariants = Assert.IsType<Button>(FindButton(window, "Manage Variants")!);
        var manageAreas = Assert.IsType<Button>(FindButton(window, "Manage Design Areas")!);
        var manageTemplates = Assert.IsType<Button>(FindButton(window, "Manage Mockup Templates")!);

        Assert.Equal("Catalog.ManageVariants", AutomationProperties.GetAutomationId(manageVariants));
        Assert.Equal("Catalog.ManageDesignAreas", AutomationProperties.GetAutomationId(manageAreas));
        Assert.Equal("Catalog.ManageMockupTemplates", AutomationProperties.GetAutomationId(manageTemplates));

        Assert.True(manageVariants.Bounds.Width > 0, "Manage buttons should be laid out.");
        Assert.Equal(manageVariants.Bounds.X, manageAreas.Bounds.X, 0.5);
        Assert.Equal(manageAreas.Bounds.X, manageTemplates.Bounds.X, 0.5);
        Assert.Equal(manageVariants.Bounds.Width, manageAreas.Bounds.Width, 0.5);
        Assert.Equal(manageAreas.Bounds.Width, manageTemplates.Bounds.Width, 0.5);

        var setup = AssertEffectivelyVisible(window, "Catalog.OfferingSetup");
        var countLabels = setup.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(IsEffectivelyVisible)
            .Where(block => block.Text?.EndsWith(" configured", StringComparison.Ordinal) == true)
            .ToArray();
        Assert.Equal(3, countLabels.Length);
        Assert.Equal(countLabels[0].Bounds.Right, countLabels[1].Bounds.Right, 0.5);
        Assert.Equal(countLabels[1].Bounds.Right, countLabels[2].Bounds.Right, 0.5);

        window.Close();
    }

    [AvaloniaFact]
    public void AvailableOptionChoiceCards_UseBorderedCardTreatmentAndStackOnNarrowWidth()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        window.Width = 1100;
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var cards = window.GetVisualDescendants().OfType<Border>()
            .Where(border => AutomationProperties.GetAutomationId(border) == "Catalog.OptionCard")
            .ToArray();
        Assert.Equal(2, cards.Length);

        var kinds = cards.Select(card => ((OfferingChoiceGroupViewModel)card.DataContext!).Option.OptionKind).ToHashSet();
        Assert.Contains(OptionKind.Color, kinds);
        Assert.Contains(OptionKind.Size, kinds);

        foreach (var card in cards)
        {
            Assert.Equal(1, card.BorderThickness.Left);
            Assert.Equal(1, card.BorderThickness.Top);
            Assert.NotNull(card.BorderBrush);
            Assert.NotNull(card.Background);
            Assert.Equal(6, card.CornerRadius.TopLeft);
        }

        var color = cards.Single(card => ((OfferingChoiceGroupViewModel)card.DataContext!).Option.OptionKind == OptionKind.Color);
        var size = cards.Single(card => ((OfferingChoiceGroupViewModel)card.DataContext!).Option.OptionKind == OptionKind.Size);
        var colorTopLeft = color.TranslatePoint(new Avalonia.Point(0, 0), window);
        var sizeTopLeft = size.TranslatePoint(new Avalonia.Point(0, 0), window);
        Assert.NotNull(colorTopLeft);
        Assert.NotNull(sizeTopLeft);
        Assert.True(colorTopLeft.Value.Y == sizeTopLeft.Value.Y,
            "Cards should sit on one row when the available width allows it.");
        Assert.True(colorTopLeft.Value.X + color.Bounds.Width <= sizeTopLeft.Value.X,
            $"Multiple cards should align on one row when the available width allows it. Color={colorTopLeft} Size={sizeTopLeft}");

        window.Width = window.MinWidth;
        window.UpdateLayout();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        window.UpdateLayout();

        var narrowColor = color.TranslatePoint(new Avalonia.Point(0, 0), window);
        var narrowSize = size.TranslatePoint(new Avalonia.Point(0, 0), window);
        Assert.True(narrowColor!.Value.Y < narrowSize!.Value.Y,
            "Cards should wrap onto a new row when the window narrows.");

        window.Close();
    }

        [AvaloniaFact]
    public async Task NonColorOptionValues_UseBoundedVirtualGridsWithSavedOrderAndAccessibleText()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        try
        {
            var catalog = viewModel.CatalogSetup!;
            var offeringId = catalog.SelectedOffering!.Id;
            var sizeOption = catalog.Options.Single(option => option.OptionKind == OptionKind.Size);
            var sizeValues = Enumerable.Range(0, 81)
                .Reverse()
                .Select(index => new OfferingOptionValue(
                    Guid.NewGuid(),
                    sizeOption.Id,
                    offeringId,
                    index == 0 ? "Extra extra large with a very long provider supplied Size name" : $"Size {index:D3}",
                    index,
                    isArchived: index == 80))
                .ToArray();
            var sizeGroup = new OfferingChoiceGroupViewModel(sizeOption, sizeValues, catalog.ArchiveOptionCommand);
            var sizeGroupIndex = catalog.AvailableChoiceGroups
                .Select((group, index) => (group, index))
                .Single(item => item.group.Option.Id == sizeOption.Id).index;
            catalog.AvailableChoiceGroups[sizeGroupIndex] = sizeGroup;

            var customOption = new OfferingOption(Guid.NewGuid(), offeringId, OptionKind.Other, "Material", 2);
            var customValues = Enumerable.Range(0, 90)
                .Reverse()
                .Select(index => new OfferingOptionValue(
                    Guid.NewGuid(),
                    customOption.Id,
                    offeringId,
                    index == 0 ? "Organic cotton blend with exceptionally long identifying details" : $"Material {index:D3}",
                    index))
                .ToArray();
            var customGroup = new OfferingChoiceGroupViewModel(customOption, customValues, catalog.ArchiveOptionCommand);
            catalog.AvailableChoiceGroups.Add(customGroup);
            var emptyOption = new OfferingOption(Guid.NewGuid(), offeringId, OptionKind.Other, "Finish", 3);
            var emptyGroup = new OfferingChoiceGroupViewModel(emptyOption, [], catalog.ArchiveOptionCommand);
            catalog.AvailableChoiceGroups.Add(emptyGroup);

            window.UpdateLayout();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal(80, sizeGroup.Values.Count);
            Assert.Equal(80, sizeGroup.ValueRows.Count);
            Assert.Equal(sizeValues.Where(value => !value.IsArchived)
                .OrderBy(value => value.SortOrder).ThenBy(value => value.Id).Select(value => value.Value),
                sizeGroup.ValueRows.Select(row => row.Value));

            var sizeCard = window.GetVisualDescendants().OfType<Border>()
                .Single(card => AutomationProperties.GetAutomationId(card) == "Catalog.OptionCard"
                    && ((OfferingChoiceGroupViewModel)card.DataContext!).Option.Id == sizeOption.Id);
            var sizeGrid = Assert.Single(sizeCard.GetVisualDescendants().OfType<VirtualDataGrid>(),
                grid => AutomationProperties.GetAutomationId(grid) == sizeGroup.ValueGridAutomationId);
            await HeadlessUiWait.UntilAsync(() => sizeGrid.GetVisualDescendants().OfType<VirtualDataRow>().Any(),
                "Size summary rows render");
            Assert.Equal(235, sizeCard.Width);
            Assert.Equal(120, sizeGrid.Bounds.Height);
            Assert.Equal("None", sizeGrid.SelectionMode.ToString());
            Assert.Equal($"Available Size values for {sizeOption.Name}", AutomationProperties.GetName(sizeGrid));
            Assert.All(sizeGrid.Columns, column =>
            {
                Assert.False(column.IsSortable);
                Assert.False(column.IsResizable);
            });
            var initialSizeRows = sizeGrid.GetVisualDescendants().OfType<VirtualDataRow>().OrderBy(row => row.Index).ToArray();
            Assert.InRange(initialSizeRows.Length, 1, sizeGroup.ValueRows.Count - 1);
            Assert.Equal(32, initialSizeRows[0].Bounds.Height);
            Assert.True(sizeGrid.Bounds.Width < sizeCard.Width);
            var firstSizeText = Assert.Single(((Control)initialSizeRows[0].Cells[0].Content!).GetVisualDescendants().OfType<TextBlock>());
            var firstSizeValue = sizeGroup.ValueRows[0].Value;
            Assert.Equal(firstSizeValue, ToolTip.GetTip(firstSizeText));
            Assert.Equal(firstSizeValue, AutomationProperties.GetName(firstSizeText));
            Assert.Contains(firstSizeValue, AutomationProperties.GetHelpText(firstSizeText)!);
            Assert.Equal(TextTrimming.CharacterEllipsis, firstSizeText.TextTrimming);

            var sizeScrollViewer = Assert.Single(sizeGrid.GetVisualDescendants().OfType<ScrollViewer>());
            sizeScrollViewer.ScrollToEnd();
            window.UpdateLayout();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var lastSizeRow = sizeGrid.GetVisualDescendants().OfType<VirtualDataRow>()
                .Single(row => row.Index == sizeGroup.ValueRows.Count - 1);
            var lastSizeText = Assert.Single(((Control)lastSizeRow.Cells[0].Content!).GetVisualDescendants().OfType<TextBlock>());
            Assert.Equal(sizeGroup.ValueRows[sizeGroup.ValueRows.Count - 1].Value, lastSizeText.Text);

            var customCard = window.GetVisualDescendants().OfType<Border>()
                .Single(card => AutomationProperties.GetAutomationId(card) == "Catalog.OptionCard"
                    && ((OfferingChoiceGroupViewModel)card.DataContext!).Option.Id == customOption.Id);
            var customGrid = Assert.Single(customCard.GetVisualDescendants().OfType<VirtualDataGrid>(),
                grid => AutomationProperties.GetAutomationId(grid) == customGroup.ValueGridAutomationId);
            Assert.Equal("Available Other values for Material", AutomationProperties.GetName(customGrid));
            Assert.Equal(90, customGroup.ValueRows.Count);
            var initialCustomRows = customGrid.GetVisualDescendants().OfType<VirtualDataRow>()
                .OrderBy(row => row.Index).ToArray();
            Assert.InRange(initialCustomRows.Length, 1, customGroup.ValueRows.Count - 1);
            var firstCustomText = Assert.Single(((Control)initialCustomRows[0].Cells[0].Content!)
                .GetVisualDescendants().OfType<TextBlock>());
            var firstCustomValue = customGroup.ValueRows[0].Value;
            Assert.Equal(firstCustomValue, ToolTip.GetTip(firstCustomText));
            Assert.Equal(firstCustomValue, AutomationProperties.GetName(firstCustomText));
            Assert.Contains(firstCustomValue, AutomationProperties.GetHelpText(firstCustomText)!);
            Assert.Equal(TextTrimming.CharacterEllipsis, firstCustomText.TextTrimming);
            var customScrollViewer = Assert.Single(customGrid.GetVisualDescendants().OfType<ScrollViewer>());
            customScrollViewer.ScrollToEnd();
            window.UpdateLayout();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var lastCustomRow = customGrid.GetVisualDescendants().OfType<VirtualDataRow>()
                .Single(row => row.Index == customGroup.ValueRows.Count - 1);
            var lastCustomText = Assert.Single(((Control)lastCustomRow.Cells[0].Content!).GetVisualDescendants().OfType<TextBlock>());
            Assert.Equal(customGroup.ValueRows[customGroup.ValueRows.Count - 1].Value, lastCustomText.Text);
            Assert.InRange(customGrid.GetVisualDescendants().OfType<VirtualDataRow>().Count(), 1, customGroup.ValueRows.Count - 1);

            var emptyCard = window.GetVisualDescendants().OfType<Border>()
                .Single(card => AutomationProperties.GetAutomationId(card) == "Catalog.OptionCard"
                    && ((OfferingChoiceGroupViewModel)card.DataContext!).Option.Id == emptyOption.Id);
            Assert.Contains(emptyCard.GetVisualDescendants().OfType<TextBlock>(),
                text => AutomationProperties.GetAutomationId(text) == emptyGroup.EmptyValueSummaryAutomationId
                    && IsEffectivelyVisible(text));
            Assert.DoesNotContain(emptyCard.GetVisualDescendants().OfType<VirtualDataGrid>(), grid => IsEffectivelyVisible(grid));

            foreach (var (card, option, group) in new[]
                     {
                         (sizeCard, sizeOption, sizeGroup),
                         (customCard, customOption, customGroup)
                     })
            {
                var manage = Assert.Single(card.GetVisualDescendants().OfType<Button>(),
                    button => button.Content?.ToString() == "Manage values");
                Assert.Same(catalog.ManageOptionCommand, manage.Command);
                Assert.Same(option, manage.CommandParameter);
                var overflow = card.GetVisualDescendants().OfType<Button>()
                    .Single(button => AutomationProperties.GetAutomationId(button) == group.OverflowAutomationId);
                Assert.Equal(group.AccessibleOverflowName, AutomationProperties.GetName(overflow));
            }

            var colorCard = window.GetVisualDescendants().OfType<Border>()
                .Single(card => AutomationProperties.GetAutomationId(card) == "Catalog.OptionCard"
                    && ((OfferingChoiceGroupViewModel)card.DataContext!).IsColor);
            Assert.Equal(0, ((OfferingChoiceGroupViewModel)colorCard.DataContext!).ValueRows.Count);
            Assert.Single(colorCard.GetVisualDescendants().OfType<VirtualDataGrid>(),
                grid => AutomationProperties.GetAutomationId(grid) == "Catalog.ColorGrid");
        }
        finally
        {
            window.Close();
        }
    }
[AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Available_colors_grid_renders_accessible_controls_templates_stripes_and_empty_states(bool dark)
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        try
        {
            var catalog = viewModel.CatalogSetup!;
            var colorCard = window.GetVisualDescendants().OfType<Border>()
                .First(border => AutomationProperties.GetAutomationId(border) == "Catalog.OptionCard"
                    && ((OfferingChoiceGroupViewModel)border.DataContext!).IsColor);
            var grid = window.GetVisualDescendants()
                .OfType<AvaloniaVirtualDataGrid.Controls.VirtualDataGrid>()
                .First(control => AutomationProperties.GetAutomationId(control) == "Catalog.ColorGrid");
            var colorOption = catalog.Options.Single(option => option.OptionKind == OptionKind.Color);
            catalog.AvailableColorsGrid.SetValues(catalog.SelectedOffering!.Id,
            [
                new OfferingOptionValue(Guid.NewGuid(), colorOption.Id, catalog.SelectedOffering.Id, "Black", 0),
                new OfferingOptionValue(Guid.NewGuid(), colorOption.Id, catalog.SelectedOffering.Id,
                    "Heather Blue with an exceptionally long catalog color name for truncation", 1)
            ]);
            await HeadlessUiWait.UntilAsync(() => grid.GetVisualDescendants()
                .OfType<AvaloniaVirtualDataGrid.Controls.VirtualDataRow>().Count() == 2,
                "color grid renders active color rows");

            var search = window.GetVisualDescendants().OfType<TextBox>()
                .First(control => AutomationProperties.GetAutomationId(control) == "Catalog.ColorSearch");
            Assert.Equal("Search Colors", AutomationProperties.GetName(search));
            var pageSize = window.GetVisualDescendants().OfType<ComboBox>()
                .First(control => AutomationProperties.GetAutomationId(control) == "Catalog.ColorPageSize");
            var sort = window.GetVisualDescendants().OfType<ComboBox>()
                .First(control => AutomationProperties.GetAutomationId(control) == "Catalog.ColorSort");
            Assert.Equal("Colors per page", AutomationProperties.GetName(pageSize));
            Assert.Equal("Sort Colors", AutomationProperties.GetName(sort));
            Assert.Equal(10, pageSize.SelectedItem);
            Assert.Equal("Configured order", sort.SelectedItem);
            Assert.Equal("Available Colors", AutomationProperties.GetName(grid));
            Assert.True(search.Focusable && search.IsTabStop && search.IsEnabled);
            Assert.True(pageSize.Focusable && pageSize.IsTabStop && pageSize.IsEnabled);
            Assert.True(sort.Focusable && sort.IsTabStop && sort.IsEnabled);

            var rows = grid.GetVisualDescendants().OfType<AvaloniaVirtualDataGrid.Controls.VirtualDataRow>().ToArray();
            Assert.Equal([false, true], rows.Select(row => ((Border)row.Cells[0].Content!).Classes.Contains("alternate")));
            Assert.Equal(0, Assert.IsAssignableFrom<ISolidColorBrush>(((Border)rows[0].Cells[0].Content!).Background).Color.A);
            Assert.True(global::Avalonia.Application.Current!.Resources.TryGetResource(
                "Token.Color.SurfaceSubtle", dark ? ThemeVariant.Dark : ThemeVariant.Light, out var subtleSurface));
            Assert.Equal(Assert.IsAssignableFrom<ISolidColorBrush>(subtleSurface).Color,
                Assert.IsAssignableFrom<ISolidColorBrush>(((Border)rows[1].Cells[0].Content!).Background).Color);
            var colorTexts = rows.SelectMany(row => ((Control)row.Cells[0].Content!).GetVisualDescendants().OfType<TextBlock>()).ToArray();
            Assert.Equal(["Black", "Heather Blue with an exceptionally long catalog color name for truncation"], colorTexts.Select(text => text.Text));
            Assert.All(colorTexts, text => Assert.Equal(TextTrimming.CharacterEllipsis, text.TextTrimming));
            Assert.All(colorTexts, text => Assert.Equal(text.Text, ToolTip.GetTip(text)));
            Assert.Equal(ScrollBarVisibility.Disabled,
                Assert.Single(grid.GetVisualDescendants().OfType<ScrollViewer>()).HorizontalScrollBarVisibility);

            search.Text = "nothing matches";
            await HeadlessUiWait.UntilAsync(() => catalog.AvailableColorsGrid.HasNoSearchResults, "search input filters color values");
            window.UpdateLayout();
            var noMatches = window.GetVisualDescendants().OfType<TextBlock>()
                .First(control => AutomationProperties.GetAutomationId(control) == "Catalog.ColorNoMatches");
            Assert.True(IsEffectivelyVisible(noMatches));
            Assert.Empty(grid.GetVisualDescendants().OfType<AvaloniaVirtualDataGrid.Controls.VirtualDataRow>());
            Assert.Equal("Showing 0 colors", window.GetVisualDescendants().OfType<TextBlock>()
                .First(control => AutomationProperties.GetAutomationId(control) == "Catalog.ColorPageSummary").Text);
            Assert.False(catalog.AvailableColorsGrid.PreviousPageCommand.CanExecute(null));
            Assert.False(catalog.AvailableColorsGrid.NextPageCommand.CanExecute(null));
            Assert.False(colorCard.GetVisualDescendants().OfType<Button>()
                .First(button => AutomationProperties.GetAutomationId(button) == "Catalog.ColorPreviousPage").IsEffectivelyEnabled);
            Assert.False(colorCard.GetVisualDescendants().OfType<Button>()
                .First(button => AutomationProperties.GetAutomationId(button) == "Catalog.ColorNextPage").IsEffectivelyEnabled);

            catalog.AvailableColorsGrid.SetValues(catalog.SelectedOffering.Id, []);
            window.UpdateLayout();
            var empty = window.GetVisualDescendants().OfType<TextBlock>()
                .First(control => AutomationProperties.GetAutomationId(control) == "Catalog.ColorNoValues");
            Assert.True(IsEffectivelyVisible(empty));
            Assert.False(IsEffectivelyVisible(search));
            Assert.Equal("Showing 0 colors", window.GetVisualDescendants().OfType<TextBlock>()
                .First(control => AutomationProperties.GetAutomationId(control) == "Catalog.ColorPageSummary").Text);
            Assert.False(catalog.AvailableColorsGrid.PreviousPageCommand.CanExecute(null));
            Assert.False(catalog.AvailableColorsGrid.NextPageCommand.CanExecute(null));
            Assert.False(colorCard.GetVisualDescendants().OfType<Button>()
                .First(button => AutomationProperties.GetAutomationId(button) == "Catalog.ColorPreviousPage").IsEffectivelyEnabled);
            Assert.False(colorCard.GetVisualDescendants().OfType<Button>()
                .First(button => AutomationProperties.GetAutomationId(button) == "Catalog.ColorNextPage").IsEffectivelyEnabled);

            var cards = window.GetVisualDescendants().OfType<Border>()
                .Where(control => AutomationProperties.GetAutomationId(control) == "Catalog.OptionCard").ToArray();
            var sizeCard = cards.Single(card => !((OfferingChoiceGroupViewModel)card.DataContext!).IsColor);
            Assert.Equal(390, colorCard.Width);
            Assert.Equal(235, sizeCard.Width);
            var sizeGroup = (OfferingChoiceGroupViewModel)sizeCard.DataContext!;
            var sizeGrid = Assert.Single(sizeCard.GetVisualDescendants().OfType<VirtualDataGrid>(),
                grid => AutomationProperties.GetAutomationId(grid) == sizeGroup.ValueGridAutomationId);
            Assert.Equal(["S", "M"], sizeGrid.GetVisualDescendants().OfType<VirtualDataRow>()
                .OrderBy(row => row.Index)
                .SelectMany(row => ((Control)row.Cells[0].Content!).GetVisualDescendants().OfType<TextBlock>())
                .Select(text => text.Text));
            var manageButton = Assert.Single(colorCard.GetVisualDescendants().OfType<Button>(),
                button => button.Content?.ToString() == "Manage values");
            Assert.Same(catalog.ManageOptionCommand, manageButton.Command);
            Assert.Same(colorOption, manageButton.CommandParameter);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void BlueprintOfferingCard_ClickOpensOfferingOverview()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        window.UpdateLayout();

        var card = Assert.Single(viewModel.BlueprintOfferingCards);
        var offeringButton = window.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => AutomationProperties.GetAutomationId(button) == "Catalog.OpenOffering"
                && ReferenceEquals(button.DataContext, card));

        Assert.NotNull(offeringButton.Command);
        Assert.Same(card, offeringButton.CommandParameter);
        offeringButton.Command.Execute(offeringButton.CommandParameter);
        window.UpdateLayout();

        Assert.True(viewModel.IsOfferingDetail);
        Assert.Equal(card.Id, viewModel.SelectedOffering?.Id);
        AssertEffectivelyVisible(window, "Catalog.OfferingStatus");

        window.Close();
    }

    [AvaloniaFact]
    public void BlueprintOfferingCard_ClickOpensOfferingAfterWorkspaceSwitch()
    {
        var window = CreateEditorWindowAfterWorkspaceSwitch();
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        window.UpdateLayout();

        var card = Assert.Single(viewModel.BlueprintOfferingCards);
        var offeringButton = window.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => AutomationProperties.GetAutomationId(button) == "Catalog.OpenOffering"
                && ReferenceEquals(button.DataContext, card));

        Assert.NotNull(offeringButton.Command);
        Assert.Same(card, offeringButton.CommandParameter);
        offeringButton.Command.Execute(offeringButton.CommandParameter);
        window.UpdateLayout();

        Assert.True(viewModel.IsOfferingDetail);
        Assert.Equal(card.Id, viewModel.SelectedOffering?.Id);
        Assert.Equal(card.Id, viewModel.CatalogSetup!.SelectedOfferingId);
        Assert.False(viewModel.CatalogSetup.IsOfferingContextUnavailable);
        AssertEffectivelyVisible(window, "Catalog.OfferingStatus");

        window.Close();
    }

    [AvaloniaFact]
    public async Task BlueprintOfferingGridKeepsAlignedSummariesFullGuidanceAndOneClickOpen()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeArchivedOffering: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        var blueprint = Assert.Single(viewModel.Products);
        viewModel.OpenProductDetailCommand.Execute(blueprint);
        window.UpdateLayout();

        var card = Assert.Single(viewModel.BlueprintOfferingCards);
        var grid = window.FindControl<VirtualDataGrid>("BlueprintOfferingGrid");
        Assert.NotNull(grid);
        Assert.Equal(6, grid!.Columns.Count);
        Assert.All(grid.Columns, column =>
        {
            Assert.False(column.IsSortable);
            Assert.False(column.IsResizable);
        });
        var archivedToggle = window.GetVisualDescendants().OfType<CheckBox>()
            .Single(checkBox => checkBox.Content as string == "Show archived Blueprint Offerings");
        Assert.False(archivedToggle.IsChecked);
        viewModel.ShowArchivedOfferings = true;
        await WaitForAsync(() => viewModel.BlueprintOfferingCards.Count == 2);
        window.UpdateLayout();
        Assert.Contains(viewModel.BlueprintOfferingCards, offering => offering.Status == "Archived");
        var activeAndArchivedRows = grid.GetVisualDescendants().OfType<VirtualDataRow>().OrderBy(row => row.Index).ToArray();
        Assert.Equal(2, activeAndArchivedRows.Length);
        Assert.All(Enumerable.Range(0, 6), column =>
        {
            Assert.Equal(activeAndArchivedRows[0].Cells[column].Bounds.X, activeAndArchivedRows[1].Cells[column].Bounds.X);
            Assert.Equal(activeAndArchivedRows[0].Cells[column].Bounds.Width, activeAndArchivedRows[1].Cells[column].Bounds.Width);
        });
        var archivedRow = Assert.Single(activeAndArchivedRows, row => ((BlueprintOfferingCardViewModel)row.DataContext!).Status == "Archived");
        Assert.Equal("Archived", Assert.Single(archivedRow.Cells[3].GetVisualDescendants().OfType<TextBlock>()).Text);
        viewModel.ShowArchivedOfferings = false;
        await WaitForAsync(() => viewModel.BlueprintOfferingCards.Count == 1);
        window.UpdateLayout();
        Assert.Single(grid.GetVisualDescendants().OfType<VirtualDataRow>());

        card = Assert.Single(viewModel.BlueprintOfferingCards);
        var detailedCard = card with
        {
            ReadinessSummary = "Mockup Templates need attention before they can be used",
            ReadinessGuidance = ["Add an active Design Area.", "Assign a compatible Color."]
        };
        viewModel.BlueprintOfferingCards[0] = detailedCard;
        window.UpdateLayout();
        await HeadlessUiWait.UntilAsync(
            () => grid.GetVisualDescendants().OfType<VirtualDataRow>().Any(row => ReferenceEquals(row.DataContext, detailedCard)),
            "Offering grid realizes the current Blueprint row");
        window.UpdateLayout();

        var row = Assert.Single(grid.GetVisualDescendants().OfType<VirtualDataRow>());
        Assert.Equal(6, row.Cells.Count);
        Assert.Equal(32, row.Bounds.Height);
        var name = Assert.Single(row.Cells[1].GetVisualDescendants().OfType<TextBlock>());
        var setup = Assert.Single(row.Cells[4].GetVisualDescendants().OfType<TextBlock>());
        var readiness = Assert.Single(row.Cells[5].GetVisualDescendants().OfType<TextBlock>());
        Assert.Equal(detailedCard.Name, name.Text);
        Assert.Equal(detailedCard.SetupSummary, setup.Text);
        Assert.Equal(detailedCard.ReadinessSummary, readiness.Text);
        Assert.Equal(detailedCard.SetupSummary, ToolTip.GetTip(setup));
        Assert.Equal(detailedCard.ReadinessDetails, ToolTip.GetTip(readiness));
        Assert.Equal(detailedCard.ReadinessDetails, AutomationProperties.GetHelpText(readiness));
        Assert.True(row.Cells[0].Bounds.Right <= row.Cells[1].Bounds.X);

        var open = Assert.Single(row.Cells[0].GetVisualDescendants().OfType<Button>());
        Assert.Equal("Open", open.Content);
        Assert.True(row.Cells[0].Bounds.Width >= open.Bounds.Width);
        Assert.Equal("Catalog.OpenOffering", AutomationProperties.GetAutomationId(open));
        Assert.Same(detailedCard, open.CommandParameter);
        Assert.NotNull(open.Command);
        var openPoint = open.TranslatePoint(new Point(open.Bounds.Width / 2, open.Bounds.Height / 2), window);
        Assert.NotNull(openPoint);
        HeadlessWindowExtensions.MouseDown(window, openPoint!.Value, MouseButton.Left, RawInputModifiers.None);
        HeadlessWindowExtensions.MouseUp(window, openPoint.Value, MouseButton.Left, RawInputModifiers.None);
        window.UpdateLayout();

        Assert.True(viewModel.IsOfferingDetail);
        Assert.Equal(detailedCard.Id, viewModel.SelectedOffering?.Id);
        Assert.Equal(blueprint.Id, viewModel.SelectedProduct?.Id);
        AssertEffectivelyVisible(window, "Catalog.OfferingStatus");

        viewModel.BackToProductCommand.Execute(null);
        window.UpdateLayout();
        var keyboardOpen = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
            button => AutomationProperties.GetAutomationId(button) == "Catalog.OpenOffering");
        keyboardOpen.Focus();
        Assert.True(keyboardOpen.IsFocused);
        HeadlessWindowExtensions.KeyPress(window, Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, string.Empty);
        window.UpdateLayout();
        Assert.True(viewModel.IsOfferingDetail);
        Assert.Equal(detailedCard.Id, viewModel.SelectedOffering?.Id);
        window.Close();
    }

    [AvaloniaFact]
    public void BlueprintOfferingGridEmptyStateKeepsTheScopedAddRoute()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, includeBlueprintOffering: false);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        var blueprint = Assert.Single(viewModel.Products);
        viewModel.OpenProductDetailCommand.Execute(blueprint);
        window.UpdateLayout();

        var grid = window.FindControl<VirtualDataGrid>("BlueprintOfferingGrid");
        Assert.NotNull(grid);
        Assert.False(IsEffectivelyVisible(grid!));
        Assert.Empty(grid!.GetVisualDescendants().OfType<VirtualDataRow>());
        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(),
            text => IsEffectivelyVisible(text) && text.Text?.StartsWith("No Blueprint Offerings yet.", StringComparison.Ordinal) == true);
        var add = FindButton(window, "Add Blueprint Offering");
        Assert.NotNull(add);
        Assert.True(add!.IsEnabled);

        add.Command!.Execute(add.CommandParameter);

        Assert.True(viewModel.IsCreatingNewOffering);
        Assert.Equal(blueprint.Id, viewModel.SelectedProduct?.Id);
        window.Close();
    }

    [AvaloniaFact]
    public async Task BlueprintArchiveRequiresWarningConfirmationAndRemovesBlueprintFromActiveProducts()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.IsBlueprintBasicsExpanded = true;
        window.UpdateLayout();

        var archive = FindButton(window, "Archive Blueprint")!;
        archive.Command!.Execute(null);
        window.UpdateLayout();
        Assert.True(viewModel.ProductArchiveWarningVisible);
        Assert.Contains(window.GetVisualDescendants().OfType<Border>(),
            border => AutomationProperties.GetAutomationId(border) == "Catalog.BlueprintArchiveWarning");

        viewModel.CancelArchiveSelectedProductCommand.Execute(null);
        Assert.False(viewModel.ProductArchiveWarningVisible);

        archive.Command!.Execute(null);
        viewModel.ConfirmArchiveSelectedProductCommand.Execute(null);
        await WaitForAsync(() => !viewModel.HasSelectedProduct);
        Assert.Empty(viewModel.Products);
        window.Close();
    }

    [AvaloniaFact]
    public async Task ArchivedBlueprintCanBePermanentlyDeletedAfterOptingIntoArchivedProducts()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.IsBlueprintBasicsExpanded = true;
        window.UpdateLayout();

        Assert.Null(FindButton(window, "Delete Blueprint"));
        Assert.Null(FindButton(window, "Delete permanently"));

        var archive = FindButton(window, "Archive Blueprint")!;
        archive.Command!.Execute(null);
        viewModel.ConfirmArchiveSelectedProductCommand.Execute(null);
        await WaitForAsync(() => !viewModel.HasSelectedProduct);
        Assert.Empty(viewModel.Products);
        Assert.Single(viewModel.ArchivedProducts);

        viewModel.ShowArchivedProducts = true;
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.ArchivedProducts));
        viewModel.IsBlueprintBasicsExpanded = true;
        window.UpdateLayout();

        var delete = FindButton(window, "Delete permanently")!;
        Assert.True(delete.IsEffectivelyEnabled);
        delete.Command!.Execute(null);
        window.UpdateLayout();
        Assert.True(viewModel.ProductDeleteWarningVisible);

        viewModel.ConfirmDeleteProductCommand.Execute(null);
        await WaitForAsync(() => !viewModel.HasSelectedProduct);

        Assert.Empty(viewModel.Products);
        Assert.Empty(viewModel.ArchivedProducts);
        window.Close();
    }

    [AvaloniaFact]
    public async Task ArchivedBlueprintCanBeReactivatedAfterConfirmation()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        var originalBlueprint = Assert.Single(viewModel.Products);
        viewModel.OpenProductDetailCommand.Execute(originalBlueprint);
        viewModel.IsBlueprintBasicsExpanded = true;
        window.UpdateLayout();

        Assert.Null(FindButton(window, "Reactivate Blueprint"));
        FindButton(window, "Archive Blueprint")!.Command!.Execute(null);
        viewModel.ConfirmArchiveSelectedProductCommand.Execute(null);
        await WaitForAsync(() => viewModel.ArchivedProducts.Any(product => product.Id == originalBlueprint.Id));

        viewModel.ShowArchivedProducts = true;
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.ArchivedProducts));
        viewModel.IsBlueprintBasicsExpanded = true;
        window.UpdateLayout();

        var reactivate = FindButton(window, "Reactivate Blueprint");
        Assert.NotNull(reactivate);
        Assert.True(reactivate!.IsEffectivelyEnabled);
        Assert.Null(FindButton(window, "Archive Blueprint"));
        reactivate.Command!.Execute(null);
        window.UpdateLayout();
        Assert.True(viewModel.ProductReactivateWarningVisible);
        Assert.Contains(window.GetVisualDescendants().OfType<Border>(),
            border => AutomationProperties.GetAutomationId(border) == "Catalog.BlueprintReactivateWarning");

        viewModel.CancelReactivateSelectedProductCommand.Execute(null);
        Assert.False(viewModel.ProductReactivateWarningVisible);
        Assert.True(viewModel.SelectedProduct!.IsArchived);

        FindButton(window, "Reactivate Blueprint")!.Command!.Execute(null);
        viewModel.ConfirmReactivateSelectedProductCommand.Execute(null);
        await WaitForAsync(() => viewModel.Products.Any(product => product.Id == originalBlueprint.Id)
            && viewModel.SelectedProduct?.Id == originalBlueprint.Id
            && viewModel.SelectedProduct.IsArchived == false);

        Assert.Empty(viewModel.ArchivedProducts);
        Assert.Null(FindButton(window, "Reactivate Blueprint"));
        Assert.NotNull(FindButton(window, "Archive Blueprint"));
        Assert.Null(FindButton(window, "Delete permanently"));
        window.Close();
    }

    [AvaloniaFact]
    public void CatalogEditorsUseCompactBasicsOnDemandDraftsAndSummaryFirstRegions()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        window.UpdateLayout();

        AssertEffectivelyVisible(window, "Catalog.BlueprintBasics");
        AssertEffectivelyVisible(window, "Catalog.BlueprintOfferingList");
        Assert.False(viewModel.IsBlueprintBasicsExpanded);
        Assert.Contains(
            window.GetVisualDescendants().OfType<ToggleButton>(),
            toggle => IsEffectivelyVisible(toggle) && string.Equals(toggle.Content as string, "Basics", StringComparison.Ordinal));
        Assert.DoesNotContain(
            window.GetVisualDescendants().OfType<ToggleButton>(),
            toggle => IsEffectivelyVisible(toggle) && string.Equals(toggle.Content as string, "Basic", StringComparison.Ordinal));
        Assert.Equal("Ready for mockup generation", Assert.Single(viewModel.BlueprintOfferingCards).Status);
        viewModel.IsBlueprintBasicsExpanded = true;
        window.UpdateLayout();
        Assert.True(viewModel.IsBlueprintBasicsExpanded);

        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        window.UpdateLayout();
        AssertEffectivelyVisible(window, "Catalog.OfferingStatus");

        viewModel.CatalogSetup!.SelectOffering(null);
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<Control>(),
            control => AutomationProperties.GetAutomationId(control) == "Catalog.OptionValueEditor");
        Assert.Empty(window.OwnedWindows.OfType<OptionValueManagementWindow>());
        var manageValues = FindButton(window, "Manage values")!;
        manageValues.Command!.Execute(manageValues.CommandParameter);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var valueDialog = Assert.Single(window.OwnedWindows.OfType<OptionValueManagementWindow>());
        Assert.Equal("Manage Color values", valueDialog.Title);
        Assert.True(valueDialog.FindControl<Button>("OptionValueDoneButton")!.IsFocused);
        valueDialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.False(viewModel.CatalogSetup!.IsManagingOptionValues);
        Assert.Empty(window.OwnedWindows.OfType<OptionValueManagementWindow>());
        Assert.True(manageValues.IsFocused);
        Assert.Null(FindButton(window, "Preview valid Variants"));
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<Control>(),
            control => AutomationProperties.GetAutomationId(control) == "Catalog.BulkVariantEditor");
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<Control>(),
            control => AutomationProperties.GetAutomationId(control) == "Catalog.AddVariantEditor");
        FindButton(window, "Bulk add")!.Command!.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var bulkDialog = Assert.Single(window.OwnedWindows.OfType<BulkAddVariantsWindow>());
        Assert.Equal("Bulk add", bulkDialog.Title);
        Assert.True(bulkDialog.FindControl<ComboBox>("BulkColorComboBox")!.IsFocused);
        Assert.Null(FindButton(window, "Save Variant"));
        bulkDialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.False(viewModel.CatalogSetup!.IsAddingBulkVariants);
        Assert.Empty(window.OwnedWindows.OfType<BulkAddVariantsWindow>());
        Assert.True(window.FindControl<Button>("BulkAddVariantButton")!.IsFocused);

        viewModel.BackToOfferingOverviewCommand.Execute(null);
        viewModel.OpenDesignAreaManagementCommand.Execute(null);
        window.UpdateLayout();
        var designCard = Assert.Single(viewModel.CatalogSetup!.DesignAreaCards);
        Assert.Equal("All active Variants", designCard.CompatibilitySummary);
        Assert.Contains("px", designCard.MaximumSizeSummary, StringComparison.Ordinal);

        viewModel.BackToOfferingOverviewCommand.Execute(null);
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();
        var templateCard = Assert.Single(viewModel.CatalogSetup.MockupTemplateCards);
        Assert.Equal("Front", templateCard.TargetDesignArea);
        Assert.Equal(1, templateCard.CurrentRevision);
        viewModel.CatalogSetup.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var templateDialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        templateDialog.UpdateLayout();
        var resolutionBox = templateDialog.GetVisualDescendants().OfType<TextBox>()
            .Single(control => AutomationProperties.GetName(control) == "Maximum mockup long edge in pixels");
        Assert.Equal("2000", resolutionBox.Text);
        Assert.Contains("Store-wide", AutomationProperties.GetHelpText(resolutionBox) ?? string.Empty, StringComparison.Ordinal);
        Assert.Contains(templateDialog.GetVisualDescendants().OfType<TextBlock>(), text =>
            IsEffectivelyVisible(text) && text.Text?.Contains("Existing mockups are unchanged", StringComparison.Ordinal) == true);
        Assert.DoesNotContain(templateDialog.GetVisualDescendants().OfType<Control>(), control =>
            AutomationProperties.GetAutomationId(control) is "Catalog.MockupPreviewRegion" or "Catalog.MockupConfigurationRegion");
        Assert.Contains(templateDialog.GetVisualDescendants().OfType<TextBlock>(), text =>
            IsEffectivelyVisible(text) && text.Text == "No source images uploaded yet. Upload an image to begin.");
        templateDialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        window.Close();
    }

    [AvaloniaFact]
    public void CatalogStrategyControlShowsManualAndExplainsFutureIntegrations()
    {
        var window = CreateEditorWindow();
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        window.UpdateLayout();

        var strategy = window.GetVisualDescendants().OfType<ComboBox>()
            .Single(control => AutomationProperties.GetAutomationId(control) == "StoreEditor.FulfillmentStrategy");
        var text = string.Join(" ", window.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text));

        Assert.Contains(FulfillmentStrategy.Manual, strategy.ItemsSource as IEnumerable<FulfillmentStrategy> ?? []);
        Assert.Contains(FulfillmentStrategy.Printify, strategy.ItemsSource as IEnumerable<FulfillmentStrategy> ?? []);
        Assert.Contains("Manual means", text, StringComparison.Ordinal);
        Assert.Contains("Shopify + Printify", text, StringComparison.Ordinal);
        Assert.Contains("standalone Printify", text, StringComparison.Ordinal);

        window.Close();
    }

    [AvaloniaFact]
    public void CatalogDetailExposesFutureTemplateStateWithoutRenderingControls()
    {
        var window = CreateEditorWindow();
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        window.UpdateLayout();

        var text = string.Join(" ", window.GetVisualDescendants().OfType<TextBlock>().Where(IsEffectivelyVisible).Select(block => block.Text));
        Assert.Contains("Manage Mockup Templates", text, StringComparison.Ordinal);
        Assert.Equal(viewModel.SelectedOffering!.Id, viewModel.CatalogSetup!.SelectedOfferingId);
        Assert.Null(FindButton(window, "Add Option"));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();
        var addOption = FindButton(window, "Add Option");
        Assert.NotNull(addOption);
        Assert.Null(FindButton(window, "Add Option Value"));
        Assert.Null(FindButton(window, "Add Mockup Template"));
        viewModel.BackToOfferingOverviewCommand.Execute(null);
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();
        Assert.NotNull(FindButton(window, "Add Mockup Template"));
        Assert.Null(FindButton(window, "Save Mockup Template"));
        Assert.Null(FindButton(window, "Link Color Option Value"));
        var mockupText = string.Join(" ", window.GetVisualDescendants().OfType<TextBlock>().Where(IsEffectivelyVisible).Select(block => block.Text));
        Assert.Contains("Provider mockup catalog data is not available", mockupText, StringComparison.Ordinal);
        viewModel.BackToOfferingOverviewCommand.Execute(null);
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();
        addOption!.Command!.Execute(addOption.CommandParameter);
        window.UpdateLayout();
        Assert.NotNull(FindButton(window, "Save Option"));
        Assert.NotNull(FindButton(window, "Cancel"));
        var buttonLabels = string.Join(" ", window.GetVisualDescendants().OfType<Button>().Select(button => button.Content as string));
        Assert.DoesNotContain("Upload", buttonLabels, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("placement", buttonLabels, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("renderer", buttonLabels, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("override", buttonLabels, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(
            window.GetVisualDescendants().OfType<ComboBox>(),
            comboBox => IsEffectivelyVisible(comboBox) && comboBox.PlaceholderText == "Select Blueprint Offering");
        Assert.DoesNotContain("Placeholders", window.GetVisualDescendants().OfType<ToggleButton>()
            .Where(IsEffectivelyVisible).Select(toggle => toggle.Content as string));

        window.Close();
    }

    [AvaloniaFact]
    public void VariantsBackControl_ShowsChevronAndBindsOfferingOverviewCommand()
    {
        var window = CreateEditorWindow();
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        var backButton = window.GetVisualDescendants()
            .OfType<Button>()
            .Where(IsEffectivelyVisible)
            .Single(value => value.Content is string label &&
                label.Contains("Back to Offering overview", StringComparison.Ordinal));

        Assert.Equal("‹  Back to Offering overview", backButton.Content);
        Assert.Same(viewModel.BackToOfferingOverviewCommand, backButton.Command);

        backButton.Command!.Execute(null);
        window.UpdateLayout();
        Assert.True(viewModel.IsOfferingDetail);

        window.Close();
    }

    [AvaloniaFact]
    public void OfferingDetailWithoutNormalizedRecordRepairsAndShowsNormalizedEditor()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: false);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        window.UpdateLayout();

        var text = string.Join(" ", window.GetVisualDescendants().OfType<TextBlock>()
            .Where(IsEffectivelyVisible)
            .Select(block => block.Text));
        Assert.DoesNotContain("could not be repaired", text, StringComparison.Ordinal);
        Assert.NotNull(FindButton(window, "Manage Variants"));
        Assert.NotNull(FindButton(window, "Manage Mockup Templates"));
        Assert.Equal(viewModel.SelectedOffering!.Id, viewModel.CatalogSetup!.SelectedOfferingId);
        Assert.DoesNotContain(
            window.GetVisualDescendants().OfType<ComboBox>(),
            comboBox => IsEffectivelyVisible(comboBox) && comboBox.PlaceholderText == "Select Blueprint Offering");

        window.Close();
    }

    [AvaloniaFact]
    public void StoreCreationControls_ExposeStableAutomationIdentifiers()
    {
        var window = CreateEditorWindow();

        var newStore = FindButton(window, "New store");
        var storeName = window.GetVisualDescendants().OfType<TextBox>()
            .Single(textBox => textBox.Name == "StoreNameTextBox");
        var save = FindButton(window, "Save");
        var activeStores = window.GetVisualDescendants().OfType<ItemsControl>()
            .Single(control => AutomationProperties.GetAutomationId(control) == "StoreEditor.ActiveStores");

        Assert.Equal("StoreEditor.NewStore", AutomationProperties.GetAutomationId(newStore));
        Assert.Equal("StoreEditor.Name", AutomationProperties.GetAutomationId(storeName));
        Assert.Equal("StoreEditor.SaveStore", AutomationProperties.GetAutomationId(save));
        Assert.NotNull(activeStores);

        window.Close();
    }

    [AvaloniaFact]
    public void NicheDetailsFields_KeepTrailingMargin()
    {
        var window = CreateEditorWindow();

        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectNichesTabCommand.Execute(null);
        window.UpdateLayout();
        window.UpdateLayout();

        var nicheFields = window.GetVisualDescendants()
            .OfType<TextBox>()
            .Where(textBox => textBox.IsVisible &&
                textBox.PlaceholderText is not null &&
                textBox.PlaceholderText is
                    "Niche name" or
                    "Description" or
                    "Audience" or
                    "Humor style" or
                    "Visual style guidance" or
                    "Constraints" or
                    "Risks" or
                    "Research notes" or
                    "Notes" &&
                textBox.Bounds.Width > 0)
            .ToArray();

        Assert.NotEmpty(nicheFields);
        Assert.All(nicheFields, textBox =>
        {
            var parent = Assert.IsAssignableFrom<Control>(textBox.Parent);
            Assert.True(parent.Bounds.Width - textBox.Bounds.Right >= 16,
                $"The {textBox.PlaceholderText} field should have a trailing margin.");
        });

        window.Close();
    }

    [AvaloniaFact]
    public void NicheDetailsFields_ExposePersistentTooltips()
    {
        var window = CreateEditorWindow();

        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectNichesTabCommand.Execute(null);
        window.UpdateLayout();
        window.UpdateLayout();

        var expectedTooltips = new Dictionary<string, string>
        {
            ["Niche name"] = "Niche name",
            ["Description"] = "Description",
            ["Audience"] = "Audience",
            ["Humor style"] = "Humor style",
            ["Visual style guidance"] = "Visual style guidance",
            ["Constraints"] = "Constraints",
            ["Risks"] = "Risks",
            ["Research notes"] = "Research notes",
            ["Notes"] = "Notes",
        };

        var nicheDetailsHeader = Assert.Single(
            window.GetVisualDescendants().OfType<TextBlock>(),
            textBlock => textBlock.IsVisible && textBlock.Text == "Niche details");
        var nicheDetailsPanel = Assert.IsType<StackPanel>(nicheDetailsHeader.Parent);
        var nicheFields = nicheDetailsPanel.GetVisualDescendants()
            .OfType<TextBox>()
            .Where(textBox => textBox.IsVisible && expectedTooltips.ContainsKey(textBox.PlaceholderText ?? string.Empty))
            .ToArray();

        Assert.Equal(expectedTooltips.Count, nicheFields.Length);
        Assert.All(nicheFields, textBox =>
            Assert.Equal(expectedTooltips[textBox.PlaceholderText!], ToolTip.GetTip(textBox)));

        window.Close();
    }
    [AvaloniaFact]
    public void OptionCardsMoveArchiveIntoOverflowMenu()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        Assert.Null(FindButton(window, "Archive Option"));
        Assert.Null(FindButton(window, "Archive option"));
        Assert.NotNull(FindButton(window, "Manage values"));

        var overflowButtons = window.GetVisualDescendants()
            .OfType<Button>()
            .Where(button => (AutomationProperties.GetAutomationId(button) ?? string.Empty).StartsWith("Catalog.OptionOverflow.", StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(2, overflowButtons.Length);

        var accessibleNames = overflowButtons
            .Select(button => AutomationProperties.GetName(button))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(new[] { "More actions for Color", "More actions for Size" }, accessibleNames);

        window.Close();
    }

    [AvaloniaFact]
    public void OptionOverflowMenu_OpensByPointerAndKeyboard()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        var overflowButton = window.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => AutomationProperties.GetName(button) == "More actions for Color");
        var flyout = Assert.IsAssignableFrom<MenuFlyout>(overflowButton.Flyout);

        var center = overflowButton.TranslatePoint(new Point(overflowButton.Bounds.Width / 2, overflowButton.Bounds.Height / 2), window) ?? default;
        HeadlessWindowExtensions.MouseDown(window, center, MouseButton.Left, RawInputModifiers.None);
        HeadlessWindowExtensions.MouseUp(window, center, MouseButton.Left, RawInputModifiers.None);
        window.UpdateLayout();
        Assert.True(flyout.IsOpen);
        flyout.Hide();

        overflowButton.Focus();
        HeadlessWindowExtensions.KeyPress(window, Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, string.Empty);
        window.UpdateLayout();
        Assert.True(flyout.IsOpen, "Enter on the focused overflow button should open the menu.");

        window.Close();
    }

    [AvaloniaFact]
    public void OptionOverflowMenu_ContainsDestructiveArchiveEntryForTheOption()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        var overflowButton = window.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => AutomationProperties.GetName(button) == "More actions for Color");
        var flyout = Assert.IsAssignableFrom<MenuFlyout>(overflowButton.Flyout);

        flyout.ShowAt(overflowButton);
        window.UpdateLayout();
        var archiveItem = flyout.Items.OfType<MenuItem>()
            .Single(item => Equals(item.Header, "Archive option"));
        Assert.Contains("danger", archiveItem.Classes);
        Assert.NotNull(archiveItem.Command);
        Assert.IsAssignableFrom<OfferingOption>(archiveItem.CommandParameter);

        window.Close();
    }

    [AvaloniaFact]
    public void OptionOverflowMenu_InvokesArchiveAndSurfacesBlockedReason()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        var overflowButton = window.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => AutomationProperties.GetName(button) == "More actions for Color");
        var flyout = Assert.IsAssignableFrom<MenuFlyout>(overflowButton.Flyout);
        flyout.ShowAt(overflowButton);
        window.UpdateLayout();
        var archiveItem = flyout.Items.OfType<MenuItem>()
            .Single(item => Equals(item.Header, "Archive option"));

        archiveItem.Command!.Execute(archiveItem.CommandParameter);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.True(viewModel.CatalogSetup!.HasError);
        Assert.Contains("referenced", viewModel.CatalogSetup.ErrorMessage, StringComparison.OrdinalIgnoreCase);

        window.Close();
    }

    [AvaloniaFact]
    public void OptionOverflowMenu_DismissalReturnsFocusAndMakesNoChange()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        var overflowButton = window.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => AutomationProperties.GetName(button) == "More actions for Color");
        overflowButton.Focus();
        window.UpdateLayout();
        Assert.True(overflowButton.IsFocused);

        var flyout = Assert.IsAssignableFrom<MenuFlyout>(overflowButton.Flyout);
        flyout.ShowAt(overflowButton);
        window.UpdateLayout();
        Assert.True(flyout.IsOpen);

        flyout.Hide();
        window.UpdateLayout();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.False(flyout.IsOpen);
        Assert.True(overflowButton.IsFocused);
        Assert.NotNull(viewModel.CatalogSetup!.AvailableChoiceGroups);
        Assert.Equal(2, viewModel.CatalogSetup.AvailableChoiceGroups.Count);

        window.Close();
    }

    [AvaloniaFact]
    public void ManageValues_OpensFocusedDialogScopedToOneOption()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        var manageValues = window.GetVisualDescendants()
            .OfType<Button>()
            .Where(IsEffectivelyVisible)
            .Single(button => string.Equals(button.Content as string, "Manage values", StringComparison.Ordinal)
                && button.DataContext is OfferingChoiceGroupViewModel group
                && group.Option.OptionKind == OptionKind.Color);
        manageValues.Command!.Execute(manageValues.CommandParameter);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var dialog = Assert.Single(window.OwnedWindows.OfType<OptionValueManagementWindow>());
        Assert.Equal("Manage Color values", dialog.Title);
        Assert.Equal(viewModel.CatalogSetup!.SelectedOptionId,
            ((OfferingChoiceGroupViewModel)manageValues.DataContext!).Option.Id);
        var doneButton = dialog.FindControl<Button>("OptionValueDoneButton")!;
        Assert.True(doneButton.IsFocused);
        Assert.NotNull(dialog.FindControl<Button>("AddOptionValueButton"));

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.Empty(window.OwnedWindows.OfType<OptionValueManagementWindow>());
        Assert.False(viewModel.CatalogSetup.IsManagingOptionValues);
        Assert.True(manageValues.IsFocused);

        window.Close();
    }

    [AvaloniaFact]
    public void ManageValues_IgnoresRequestsAfterEditorCloses()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);

        window.Close();

        viewModel.CatalogSetup!.ManageOptionCommand.Execute(
            viewModel.CatalogSetup.AvailableChoiceGroups.First().Option);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.False(viewModel.CatalogSetup.IsManagingOptionValues);
        Assert.Empty(window.OwnedWindows.OfType<OptionValueManagementWindow>());
    }

    [AvaloniaFact]
    public void ManageValues_ArchiveActionsAreCompactTargetSpecificAndKeepLongValuesReadable()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        foreach (var kind in new[] { OptionKind.Color, OptionKind.Size })
        {
            var group = viewModel.CatalogSetup!.AvailableChoiceGroups.Single(candidate => candidate.Option.OptionKind == kind);
            viewModel.CatalogSetup.ManageOptionCommand.Execute(group.Option);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var standardDialog = Assert.Single(window.OwnedWindows.OfType<OptionValueManagementWindow>());
            var standardActions = standardDialog.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => string.Equals(button.Content as string, "Archive", StringComparison.Ordinal))
                .ToArray();
            Assert.Equal(group.Values.Count, standardActions.Length);
            Assert.All(standardActions, button =>
            {
                var optionValue = Assert.IsType<OfferingOptionValue>(button.DataContext);
                Assert.Equal($"Archive {optionValue.Value}", AutomationProperties.GetName(button));
                Assert.Contains("compactDanger", button.Classes);
            });

            standardDialog.Close();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }

        viewModel.CatalogSetup!.SelectedOptionKind = OptionKind.Other;
        viewModel.CatalogSetup.OptionName = "Material";
        viewModel.CatalogSetup.StartAddOptionCommand.Execute(null);
        viewModel.CatalogSetup.CreateOptionCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        var customOption = viewModel.CatalogSetup.AvailableChoiceGroups
            .Single(group => group.Option.OptionKind == OptionKind.Other);
        viewModel.CatalogSetup.ManageOptionCommand.Execute(customOption.Option);
        viewModel.CatalogSetup.StartAddOptionValueCommand.Execute(null);
        const string longValue = "Extraordinarily long recycled cotton blend material value";
        viewModel.CatalogSetup.OptionValue = longValue;
        viewModel.CatalogSetup.CreateOptionValueCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var dialog = Assert.Single(window.OwnedWindows.OfType<OptionValueManagementWindow>());
        dialog.UpdateLayout();
        var archive = dialog.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => string.Equals(button.Content as string, "Archive", StringComparison.Ordinal));
        var value = Assert.IsType<OfferingOptionValue>(archive.DataContext);
        var valueText = dialog.GetVisualDescendants()
            .OfType<TextBlock>()
            .Single(text => string.Equals(text.Text, longValue, StringComparison.Ordinal));

        Assert.Equal(longValue, value.Value);
        Assert.Contains("compactDanger", archive.Classes);
        Assert.DoesNotContain("danger", archive.Classes);
        Assert.Equal(new Thickness(7, 4), archive.Padding);
        Assert.Equal($"Archive {longValue}", AutomationProperties.GetName(archive));
        Assert.Same(viewModel.CatalogSetup.ArchiveOptionValueCommand, archive.Command);
        Assert.Same(value, archive.CommandParameter);
        Assert.Equal(Avalonia.Media.TextWrapping.Wrap, valueText.TextWrapping);
        var valueEnd = valueText.TranslatePoint(new Point(valueText.Bounds.Width, valueText.Bounds.Height / 2), dialog);
        var archiveStart = archive.TranslatePoint(new Point(0, archive.Bounds.Height / 2), dialog);
        Assert.True(valueEnd is { } valueEndPoint && archiveStart is { } archiveStartPoint && valueEndPoint.X <= archiveStartPoint.X,
            "Value text must not overlap the Archive action in the dialog's coordinate space.");

        archive.Command!.Execute(archive.CommandParameter);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        dialog.UpdateLayout();

        Assert.DoesNotContain(viewModel.CatalogSetup.AvailableValues, candidate => candidate.Id == value.Id);
        Assert.DoesNotContain(dialog.GetVisualDescendants().OfType<Button>(),
            button => string.Equals(AutomationProperties.GetName(button), $"Archive {longValue}", StringComparison.Ordinal));

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void ManageValues_AllowsOnlyOneDialogAtATime()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        var manageValues = FindButton(window, "Manage values")!;
        manageValues.Command!.Execute(manageValues.CommandParameter);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.Single(window.OwnedWindows.OfType<OptionValueManagementWindow>());
        var originalOptionId = viewModel.CatalogSetup!.SelectedOptionId;

        viewModel.CatalogSetup.ManageOptionCommand.Execute(
            viewModel.CatalogSetup.AvailableChoiceGroups.First(option => option.Option.OptionKind == OptionKind.Size).Option);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.Single(window.OwnedWindows.OfType<OptionValueManagementWindow>());
        Assert.Equal(originalOptionId, viewModel.CatalogSetup.SelectedOptionId);
        Assert.Equal("Manage Color values", Assert.Single(window.OwnedWindows.OfType<OptionValueManagementWindow>()).Title);
        foreach (var dialog in window.OwnedWindows.OfType<OptionValueManagementWindow>().ToArray()) dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        window.Close();
    }

    [AvaloniaFact]
    public void ManageValues_EscapeClosesDialogAndDiscardsAddValueDraft()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        var manageValues = FindButton(window, "Manage values")!;
        manageValues.Command!.Execute(manageValues.CommandParameter);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var dialog = Assert.Single(window.OwnedWindows.OfType<OptionValueManagementWindow>());

        viewModel.CatalogSetup!.StartAddOptionValueCommand.Execute(null);
        viewModel.CatalogSetup.OptionValue = "Navy";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.True(viewModel.CatalogSetup.IsAddingOptionValue);

        HeadlessWindowExtensions.KeyPress(dialog, Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, string.Empty);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.Empty(window.OwnedWindows.OfType<OptionValueManagementWindow>());
        Assert.False(viewModel.CatalogSetup.IsManagingOptionValues);
        Assert.False(viewModel.CatalogSetup.IsAddingOptionValue);
        Assert.Equal(string.Empty, viewModel.CatalogSetup.OptionValue);
        Assert.True(manageValues.IsFocused);
        Assert.Single(viewModel.CatalogSetup.AvailableChoiceGroups.Single(group => group.Option.OptionKind == OptionKind.Color).Values);

        window.Close();
    }

    [AvaloniaFact]
    public void ManageValues_CancelClosesDialogAndDiscardsAddValueDraft()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        var manageValues = FindButton(window, "Manage values")!;
        manageValues.Command!.Execute(manageValues.CommandParameter);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(window.OwnedWindows.OfType<OptionValueManagementWindow>());

        viewModel.CatalogSetup!.StartAddOptionValueCommand.Execute(null);
        viewModel.CatalogSetup.OptionValue = "Navy";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        dialog.FindControl<Button>("OptionValueCancelButton")!.RaiseEvent(
            new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Empty(window.OwnedWindows.OfType<OptionValueManagementWindow>());
        Assert.False(viewModel.CatalogSetup.IsManagingOptionValues);
        Assert.False(viewModel.CatalogSetup.IsAddingOptionValue);
        Assert.Equal(string.Empty, viewModel.CatalogSetup.OptionValue);
        Assert.True(manageValues.IsFocused);
        Assert.Single(viewModel.CatalogSetup.AvailableChoiceGroups.Single(group => group.Option.OptionKind == OptionKind.Color).Values);

        window.Close();
    }

    [AvaloniaFact]
    public void ManageValues_OpensSameDialogForCustomOptionKind()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        viewModel.CatalogSetup!.SelectedOptionKind = OptionKind.Other;
        viewModel.CatalogSetup.OptionName = "Material";
        viewModel.CatalogSetup.StartAddOptionCommand.Execute(null);
        window.UpdateLayout();
        viewModel.CatalogSetup.CreateOptionCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var customManageValues = window.GetVisualDescendants()
            .OfType<Button>()
            .Where(IsEffectivelyVisible)
            .Single(button => string.Equals(button.Content as string, "Manage values", StringComparison.Ordinal)
                && button.DataContext is OfferingChoiceGroupViewModel group
                && group.Option.OptionKind == OptionKind.Other);
        customManageValues.Command!.Execute(customManageValues.CommandParameter);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var dialog = Assert.Single(window.OwnedWindows.OfType<OptionValueManagementWindow>());
        Assert.Equal("Manage Material values", dialog.Title);

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void ManageValues_OfferingSwitchClosesDialogWithoutStaleEditing()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        var manageValues = FindButton(window, "Manage values")!;
        manageValues.Command!.Execute(manageValues.CommandParameter);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.Single(window.OwnedWindows.OfType<OptionValueManagementWindow>());

        viewModel.CatalogSetup!.SelectOffering(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.Empty(window.OwnedWindows.OfType<OptionValueManagementWindow>());
        Assert.False(viewModel.CatalogSetup.IsManagingOptionValues);

        window.Close();
    }

    [AvaloniaFact]
    public void AddVariant_OpensFocusedDialogScopedToOffering()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        FindButton(window, "Add Variant")!.Command!.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var dialog = Assert.Single(window.OwnedWindows.OfType<AddVariantWindow>());
        Assert.Equal("Add Variant", dialog.Title);
        Assert.Equal(viewModel.CatalogSetup!.SelectedOfferingId, viewModel.SelectedOffering!.Id);
        Assert.True(dialog.FindControl<TextBox>("VariantNameTextBox")!.IsFocused);
        Assert.NotNull(dialog.FindControl<Button>("SaveVariantButton"));

        dialog.FindControl<Button>("AddVariantCancelButton")!.RaiseEvent(
            new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.Empty(window.OwnedWindows.OfType<AddVariantWindow>());
        Assert.False(viewModel.CatalogSetup.IsAddingVariant);
        Assert.True(window.FindControl<Button>("AddVariantButton")!.IsFocused);

        window.Close();
    }

    [AvaloniaFact]
    public async Task BulkAdd_GridShowsPreviewAndOnlyCreatesAfterExplicitConfirmation()
    {
        var provider = new BulkPreviewProviderCatalog();
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true,
            includeOfferingOptions: true, providerCatalog: provider);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        try
        {
            viewModel.SelectProductsTabCommand.Execute(null);
            viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
            viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
            viewModel.OpenVariantManagementCommand.Execute(null);
            window.UpdateLayout();
            var bulkAdd = window.FindControl<Button>("BulkAddVariantButton")!;
            bulkAdd.Focus();
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, string.Empty);
            await HeadlessUiWait.UntilAsync(() => window.OwnedWindows.OfType<BulkAddVariantsWindow>().Any(), "bulk add dialog opens");
            var dialog = Assert.Single(window.OwnedWindows.OfType<BulkAddVariantsWindow>());
            var catalog = viewModel.CatalogSetup!;
            var color = Assert.Single(catalog.AvailableColors);
            provider.Combinations.UnionWith(catalog.BulkSizeChoices.Select(size => new ProviderCatalogCombination(color.Id, size.Value.Id)));
            dialog.FindControl<ComboBox>("BulkColorComboBox")!.SelectedItem = color;
            dialog.UpdateLayout();
            foreach (var size in dialog.GetVisualDescendants().OfType<CheckBox>())
            {
                size.Focus();
                dialog.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, string.Empty);
                dialog.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, string.Empty);
            }
            Assert.Equal(2, catalog.BulkSizeChoices.Count(choice => choice.IsSelected));
            var grid = dialog.FindControl<AvaloniaVirtualDataGrid.Controls.VirtualDataGrid>("BulkPreviewGrid")!;
            Assert.False(grid.IsVisible);
            var preview = FindButton(dialog, "Preview valid Variants")!;
            Assert.True(preview.IsEnabled);
            preview.Focus();
            dialog.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, string.Empty);
            var previewTask = Assert.IsType<AsyncRelayCommand>(preview.Command).ExecutionTask;
            Assert.NotNull(previewTask);
            await previewTask;
            Assert.Equal(2, catalog.BulkPreviewCandidates.Count);
            await HeadlessUiWait.UntilAsync(() =>
            {
                dialog.UpdateLayout();
                return grid.GetVisualDescendants().OfType<AvaloniaVirtualDataGrid.Controls.VirtualDataRow>().Count() == 2;
            }, "provider preview renders both sizes");

            var rows = grid.GetVisualDescendants().OfType<AvaloniaVirtualDataGrid.Controls.VirtualDataRow>().ToArray();
            var duplicate = Assert.Single(rows, row => Assert.IsType<TextBlock>(row.Cells[0].Content).Text == "S");
            Assert.Equal("A sellable Variant already exists.", Assert.IsType<TextBlock>(duplicate.Cells[1].Content).Text);
            var eligible = Assert.Single(rows, row => Assert.IsType<TextBlock>(row.Cells[0].Content).Text == "M");
            Assert.True(string.IsNullOrEmpty(Assert.IsType<TextBlock>(eligible.Cells[1].Content).Text));
            Assert.Single(catalog.SellableVariantRows);

            // Changing a size invalidates the snapshot; the next Preview must replace it.
            var medium = dialog.GetVisualDescendants().OfType<CheckBox>().Single(check => (check.Content as string) == "M");
            medium.Focus();
            dialog.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, string.Empty);
            dialog.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, string.Empty);
            Assert.False(grid.IsVisible);
            Assert.Empty(catalog.BulkPreviewCandidates);
            dialog.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, string.Empty);
            dialog.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, string.Empty);
            preview.Focus();
            dialog.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, string.Empty);
            await HeadlessUiWait.UntilAsync(() => !catalog.IsBusy && catalog.BulkPreviewCandidates.Count == 2, "refreshed preview completes");
            dialog.UpdateLayout();
            var confirm = FindButton(dialog, "Create previewed Variants")!;
            Assert.True(confirm.IsEnabled);
            confirm.Focus();
            dialog.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, string.Empty);
            await HeadlessUiWait.UntilAsync(() => !dialog.IsVisible && catalog.SellableVariantRows.Count == 2, "explicit Create adds only the eligible Variant and closes the dialog");
            Assert.False(catalog.IsAddingBulkVariants);
            Assert.Empty(catalog.BulkPreviewCandidates);
        }
        finally
        {
            foreach (var dialog in window.OwnedWindows.OfType<Window>().ToArray()) dialog.Close();
            window.Close();
        }
    }

    private sealed class BulkPreviewProviderCatalog : IProviderCatalogCandidateSource
    {
        public HashSet<ProviderCatalogCombination> Combinations { get; } = [];

        public Task<ProviderCatalogCandidateDescriptor> LoadAsync(OfferingContext context, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ProviderCatalogCandidateDescriptor(context, true, null, Combinations));
    }

    [AvaloniaFact]
    public void BulkAdd_OpensFocusedDialogScopedToOffering()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        FindButton(window, "Bulk add")!.Command!.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var dialog = Assert.Single(window.OwnedWindows.OfType<BulkAddVariantsWindow>());
        Assert.Equal("Bulk add", dialog.Title);
        Assert.Equal(viewModel.CatalogSetup!.SelectedOfferingId, viewModel.SelectedOffering!.Id);
        Assert.True(dialog.FindControl<ComboBox>("BulkColorComboBox")!.IsFocused);
        Assert.NotNull(dialog.GetVisualDescendants().OfType<Button>().Single(b => (b.Content as string) == "Preview valid Variants"));

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.Empty(window.OwnedWindows.OfType<BulkAddVariantsWindow>());
        Assert.False(viewModel.CatalogSetup.IsAddingBulkVariants);
        Assert.True(window.FindControl<Button>("BulkAddVariantButton")!.IsFocused);

        window.Close();
    }

    [AvaloniaFact]
    public void VariantCreation_AllowsOnlyOneDialogAtATime()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        FindButton(window, "Add Variant")!.Command!.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.Single(window.OwnedWindows.OfType<AddVariantWindow>());
        Assert.Empty(window.OwnedWindows.OfType<BulkAddVariantsWindow>());

        viewModel.CatalogSetup!.StartBulkVariantsCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.True(viewModel.CatalogSetup.IsAddingVariant);
        Assert.False(viewModel.CatalogSetup.IsAddingBulkVariants);
        Assert.Single(window.OwnedWindows.OfType<AddVariantWindow>());
        Assert.Empty(window.OwnedWindows.OfType<BulkAddVariantsWindow>());

        Assert.Single(window.OwnedWindows.OfType<Window>());
        foreach (var dialog in window.OwnedWindows.OfType<Window>().ToArray()) dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.Empty(window.OwnedWindows.OfType<Window>());

        FindButton(window, "Bulk add")!.Command!.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.Single(window.OwnedWindows.OfType<BulkAddVariantsWindow>());
        Assert.Empty(window.OwnedWindows.OfType<AddVariantWindow>());
        Assert.Single(window.OwnedWindows.OfType<Window>());

        foreach (var dialog in window.OwnedWindows.OfType<Window>().ToArray()) dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        window.Close();
    }

    [AvaloniaFact]
    public void VariantCreation_EscapeClosesAndDiscardsDraft()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        FindButton(window, "Add Variant")!.Command!.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var dialog = Assert.Single(window.OwnedWindows.OfType<AddVariantWindow>());

        viewModel.CatalogSetup!.VariantName = "Draft";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.True(viewModel.CatalogSetup.IsAddingVariant);

        HeadlessWindowExtensions.KeyPress(dialog, Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, string.Empty);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.Empty(window.OwnedWindows.OfType<AddVariantWindow>());
        Assert.False(viewModel.CatalogSetup.IsAddingVariant);
        Assert.Equal(string.Empty, viewModel.CatalogSetup.VariantName);
        Assert.Single(viewModel.CatalogSetup.SellableVariantRows);
        Assert.True(window.FindControl<Button>("AddVariantButton")!.IsFocused);

        window.Close();
    }

    [AvaloniaFact]
    public void VariantCreation_OfferingSwitchClosesDialog()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        FindButton(window, "Add Variant")!.Command!.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.Single(window.OwnedWindows.OfType<AddVariantWindow>());

        viewModel.CatalogSetup!.SelectOffering(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.Empty(window.OwnedWindows.OfType<AddVariantWindow>());
        Assert.False(viewModel.CatalogSetup.IsAddingVariant);

        window.Close();
    }

    [AvaloniaFact]
    public void VariantCreation_SuccessClosesDialogAndRefreshesList()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();
        Assert.Single(viewModel.CatalogSetup!.SellableVariantRows);

        FindButton(window, "Add Variant")!.Command!.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var dialog = Assert.Single(window.OwnedWindows.OfType<AddVariantWindow>());

        var medium = viewModel.CatalogSetup.VariantValueChoices.Single(v => v.Value.Value == "M");
        medium.IsSelected = true;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.True(viewModel.CatalogSetup.CreateVariantCommand.CanExecute(null));
        Assert.True(dialog.IsVisible);

        viewModel.CatalogSetup.CreateVariantCommand.Execute(null);
        Assert.False(viewModel.CatalogSetup.HasError, $"Error: {viewModel.CatalogSetup.ErrorMessage}");
        Assert.False(viewModel.CatalogSetup.IsAddingVariant);
        Assert.Equal(2, viewModel.CatalogSetup.SellableVariantRows.Count);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.Equal(viewModel.SelectedOffering!.Id, viewModel.CatalogSetup.SelectedOfferingId);

        window.Close();
    }

    [AvaloniaFact]
    public void ParentScreen_RendersNoInlineCreationEditor()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenVariantManagementCommand.Execute(null);
        window.UpdateLayout();

        Assert.DoesNotContain(window.GetVisualDescendants().OfType<Control>(),
            control => AutomationProperties.GetAutomationId(control) == "Catalog.BulkVariantEditor");
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<Control>(),
            control => AutomationProperties.GetAutomationId(control) == "Catalog.AddVariantEditor");
        Assert.NotNull(FindButton(window, "Add Variant"));
        Assert.NotNull(FindButton(window, "Bulk add"));

        window.Close();
    }

    [AvaloniaFact]
    public async Task DesignAreaGrid_AlignsSummariesAndKeepsRowActionsTogether()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenDesignAreaManagementCommand.Execute(null);
        var catalog = viewModel.CatalogSetup!;
        var original = Assert.Single(catalog.DesignAreaCards);
        var card = original with
        {
            Name = "Front printable area with a deliberately long name",
            Placement = "Front center printable placement",
            CompatibilitySummary = "23 compatible active Variants",
            IsPrimaryForArtworkGeneration = true
        };
        catalog.DesignAreaCards[0] = card;
        catalog.DesignAreaCards.Add(original with { Id = Guid.NewGuid(), Name = "Back", Placement = "Back" });
        window.UpdateLayout();

        var grid = window.FindControl<VirtualDataGrid>("DesignAreaGrid")!;
        var provider = Assert.IsType<InMemoryDataProvider<DesignAreaCardViewModel>>(grid.ItemsSource);
        Assert.Equal(2, provider.Count);
        await HeadlessUiWait.UntilAsync(
            () => grid.GetVisualDescendants().OfType<AvaloniaVirtualDataGrid.Controls.VirtualDataRow>().Count() == 2,
            "Design Area grid realizes both active rows");
        window.UpdateLayout();

        var rows = grid.GetVisualDescendants().OfType<AvaloniaVirtualDataGrid.Controls.VirtualDataRow>()
            .OrderBy(row => row.Index).ToArray();
        Assert.Equal(2, rows.Length);
        Assert.All(rows, row =>
        {
            Assert.Equal(5, row.Cells.Count);
            Assert.Equal(32, row.Bounds.Height);
        });

        var headings = grid.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text).ToHashSet(StringComparer.Ordinal);
        Assert.All(new[] { "Name", "Placement", "Maximum size", "Compatibility", "Actions" }, heading => Assert.Contains(heading, headings));
        Assert.All(Enumerable.Range(0, 5), column =>
        {
            Assert.Equal(rows[0].Cells[column].Bounds.X, rows[1].Cells[column].Bounds.X);
            Assert.Equal(rows[0].Cells[column].Bounds.Width, rows[1].Cells[column].Bounds.Width);
        });

        var firstRow = rows.Single(row => ReferenceEquals(row.DataContext, card));
        var name = Assert.Single(firstRow.Cells[0].GetVisualDescendants().OfType<TextBlock>());
        var placement = Assert.Single(firstRow.Cells[1].GetVisualDescendants().OfType<TextBlock>());
        var maximum = Assert.Single(firstRow.Cells[2].GetVisualDescendants().OfType<TextBlock>());
        var compatibility = firstRow.Cells[3].GetVisualDescendants().OfType<TextBlock>()
            .Single(text => text.Text == card.CompatibilitySummary);
        var primary = firstRow.Cells[3].GetVisualDescendants().OfType<TextBlock>()
            .Single(text => text.Text == "Primary");

        Assert.Equal(card.Name, name.Text);
        Assert.Equal(card.Name, ToolTip.GetTip(name));
        Assert.Equal(card.Name, AutomationProperties.GetName(name));
        Assert.Equal(card.Placement, placement.Text);
        Assert.Equal(card.Placement, ToolTip.GetTip(placement));
        Assert.Contains("px", maximum.Text, StringComparison.Ordinal);
        Assert.Equal(card.CompatibilitySummary, compatibility.Text);
        Assert.Equal(card.CompatibilityAccessibilitySummary, ToolTip.GetTip(compatibility));
        Assert.Equal(card.CompatibilityAccessibilitySummary, AutomationProperties.GetName(compatibility));
        Assert.True(IsEffectivelyVisible(primary));
        Assert.Equal("Primary for artwork generation", ToolTip.GetTip(primary));
        Assert.Equal("Primary for artwork generation", AutomationProperties.GetName(primary));

        var editButton = Assert.Single(firstRow.Cells[4].GetVisualDescendants().OfType<Button>(),
            button => button.Classes.Contains("designAreaEdit"));
        var archiveButton = Assert.Single(firstRow.Cells[4].GetVisualDescendants().OfType<Button>(),
            button => button.Classes.Contains("designAreaArchive"));

        Assert.Same(card, editButton.CommandParameter);
        Assert.Same(card, archiveButton.CommandParameter);
        Assert.Equal("Edit Design Area " + card.Name, AutomationProperties.GetName(editButton));
        Assert.Equal("Archive Design Area " + card.Name, AutomationProperties.GetName(archiveButton));
        Assert.Equal(editButton.Bounds.Y, archiveButton.Bounds.Y, 0.5);
        Assert.True(archiveButton.Bounds.X > editButton.Bounds.X,
            "Archive button should be to the right of Edit button.");
        Assert.True(editButton.TabIndex <= archiveButton.TabIndex,
            "Edit should appear before Archive in tab order.");
        Assert.NotNull(editButton.Command);
        Assert.NotNull(archiveButton.Command);

        window.Close();
    }

    [AvaloniaFact]
    public async Task DesignAreaGrid_RowButtonsSupportPointerAndKeyboardWithExistingFocusBehavior()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenDesignAreaManagementCommand.Execute(null);
        window.UpdateLayout();

        var card = Assert.Single(viewModel.CatalogSetup!.DesignAreaCards);
        var editButton = window.FindControl<VirtualDataGrid>("DesignAreaGrid")!
            .GetVisualDescendants().OfType<Button>()
            .Single(button => button.Classes.Contains("designAreaEdit")
                && button.CommandParameter is DesignAreaCardViewModel row
                && row.Id == card.Id);
        var editPosition = editButton.TranslatePoint(new Point(editButton.Bounds.Width / 2, editButton.Bounds.Height / 2), window);
        Assert.NotNull(editPosition);
        HeadlessWindowExtensions.MouseDown(window, editPosition!.Value, MouseButton.Left, RawInputModifiers.None);
        HeadlessWindowExtensions.MouseUp(window, editPosition.Value, MouseButton.Left, RawInputModifiers.None);
        await HeadlessUiWait.UntilAsync(
            () => window.OwnedWindows.OfType<DesignAreaEditorWindow>().Any(),
            "pointer Edit opens the Design Area dialog");
        window.UpdateLayout();

        var editor = Assert.Single(window.OwnedWindows.OfType<DesignAreaEditorWindow>());
        Assert.Equal(card.Id, viewModel.CatalogSetup.SelectedPlaceholderId);
        editor.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        editButton = window.FindControl<VirtualDataGrid>("DesignAreaGrid")!
            .GetVisualDescendants().OfType<Button>()
            .Single(button => button.Classes.Contains("designAreaEdit")
                && button.CommandParameter is DesignAreaCardViewModel row
                && row.Id == card.Id);
        Assert.True(editButton.IsFocused);

        var archiveButton = window.FindControl<VirtualDataGrid>("DesignAreaGrid")!
            .GetVisualDescendants().OfType<Button>()
            .Single(button => button.Classes.Contains("designAreaArchive")
                && button.CommandParameter is DesignAreaCardViewModel row
                && row.Id == card.Id);
        var archivePosition = archiveButton.TranslatePoint(new Point(archiveButton.Bounds.Width / 2, archiveButton.Bounds.Height / 2), window);
        Assert.NotNull(archivePosition);
        HeadlessWindowExtensions.MouseDown(window, archivePosition!.Value, MouseButton.Left, RawInputModifiers.None);
        HeadlessWindowExtensions.MouseUp(window, archivePosition.Value, MouseButton.Left, RawInputModifiers.None);
        await HeadlessUiWait.UntilAsync(
            () => window.OwnedWindows.OfType<DesignAreaArchiveConfirmationWindow>().Any(),
            "pointer Archive opens the existing confirmation");
        window.UpdateLayout();

        var confirmation = Assert.Single(window.OwnedWindows.OfType<DesignAreaArchiveConfirmationWindow>());
        Assert.Equal(card.Id, viewModel.CatalogSetup.PendingDesignAreaArchiveId);
        confirmation.Close(false);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.True(archiveButton.IsFocused);
        Assert.Single(viewModel.CatalogSetup.DesignAreaCards);

        archiveButton.Focus();
        HeadlessWindowExtensions.KeyPress(window, Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, string.Empty);
        await HeadlessUiWait.UntilAsync(
            () => window.OwnedWindows.OfType<DesignAreaArchiveConfirmationWindow>().Any(),
            "keyboard Archive opens the existing confirmation");
        Assert.Equal(card.Id, viewModel.CatalogSetup.PendingDesignAreaArchiveId);
        Assert.Single(window.OwnedWindows.OfType<DesignAreaArchiveConfirmationWindow>()).Close(false);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        window.Close();
    }

    [AvaloniaFact]
    public void DesignAreaGrid_UsesNormalWidthAndScrollsAtMinimumWidthWithoutHidingAdd()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenDesignAreaManagementCommand.Execute(null);
        window.UpdateLayout();

        var grid = window.FindControl<VirtualDataGrid>("DesignAreaGrid")!;
        var scrollViewer = Assert.Single(grid.GetVisualDescendants().OfType<ScrollViewer>());
        var normalRow = Assert.Single(grid.GetVisualDescendants().OfType<AvaloniaVirtualDataGrid.Controls.VirtualDataRow>());
        var normalActionColumnEnd = normalRow.Cells[4].TranslatePoint(
            new Point(normalRow.Cells[4].Bounds.Width, 0), scrollViewer);
        Assert.NotNull(normalActionColumnEnd);
        Assert.True(normalActionColumnEnd!.Value.X <= scrollViewer.Viewport.Width,
            $"All declared columns should fit at the normal width; action end={normalActionColumnEnd.Value.X}, viewport={scrollViewer.Viewport.Width}, extent={scrollViewer.Extent.Width}.");

        window.Width = 720;
        window.UpdateLayout();
        Assert.Equal(ScrollBarVisibility.Auto, scrollViewer.HorizontalScrollBarVisibility);
        Assert.True(scrollViewer.Extent.Width > scrollViewer.Viewport.Width,
            $"The minimum-width grid should scroll horizontally; extent={scrollViewer.Extent.Width}, viewport={scrollViewer.Viewport.Width}.");

        scrollViewer.ScrollToEnd();
        window.UpdateLayout();
        var archiveButton = Assert.Single(grid.GetVisualDescendants().OfType<Button>(),
            button => button.Classes.Contains("designAreaArchive"));
        Assert.True(IsEffectivelyVisible(archiveButton));
        Assert.True(FindButton(window, "Add Design Area")!.IsVisible);
        Assert.True(AssertEffectivelyVisible(window, "Catalog.DesignAreaList").Bounds.Width > 0);

        window.Close();
    }

    [AvaloniaFact]
    public void DesignAreaGrid_EmptyOfferingKeepsAddActionVisible()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true,
            includeOfferingOptions: true, includeOfferingDependents: false, includeDesignArea: false);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenDesignAreaManagementCommand.Execute(null);
        window.UpdateLayout();

        var catalog = viewModel.CatalogSetup!;
        Assert.Empty(catalog.DesignAreaCards);

        var emptyMessage = window.GetVisualDescendants().OfType<TextBlock>()
            .Single(text => text.Text == "No Design Areas configured.");
        Assert.True(IsEffectivelyVisible(emptyMessage));
        var grid = window.FindControl<VirtualDataGrid>("DesignAreaGrid")!;
        Assert.Empty(Assert.IsType<InMemoryDataProvider<DesignAreaCardViewModel>>(grid.ItemsSource));
        Assert.True(IsEffectivelyVisible(FindButton(window, "Add Design Area")!));

        window.Close();
    }

    [AvaloniaFact]
    public void DesignAreaSaveButton_UsesSentenceCaseLabel()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenDesignAreaManagementCommand.Execute(null);
        window.UpdateLayout();

        viewModel.CatalogSetup!.StartAddPlaceholderCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var dialog = Assert.Single(window.OwnedWindows.OfType<DesignAreaEditorWindow>());
        dialog.UpdateLayout();

        var saveButton = FindButton(dialog, "Save design area");
        Assert.NotNull(saveButton);
        Assert.Null(FindButton(dialog, "Save Design Area"));
        Assert.Null(FindButton(dialog, "Save design"));
        Assert.NotNull(saveButton!.Command);

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void DesignAreaManagement_UsesListOnlySurfaceAndGuardedAddDialog()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenDesignAreaManagementCommand.Execute(null);
        window.UpdateLayout();

        var list = AssertEffectivelyVisible(window, "Catalog.DesignAreaList");
        Assert.True(list.Bounds.Width > 500, "The Design Area collection should use the full management width.");
        Assert.Empty(window.OwnedWindows.OfType<DesignAreaEditorWindow>());
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<Control>(), control =>
            AutomationProperties.GetAutomationId(control) == "Catalog.DesignAreaEditorDialog");

        var add = FindButton(window, "Add Design Area")!;
        add.Command!.Execute(add.CommandParameter);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var dialog = Assert.Single(window.OwnedWindows.OfType<DesignAreaEditorWindow>());
        dialog.UpdateLayout();
        Assert.Equal("Add Design Area", dialog.Title);
        Assert.Equal(window, dialog.Owner);
        Assert.True(viewModel.CatalogSetup!.IsAddingPlaceholder);
        Assert.False(viewModel.CatalogSetup.IsEditingDesignArea);
        Assert.False(viewModel.CatalogSetup.HasMeaningfulDesignAreaDraft);
        Assert.True(dialog.FindControl<TextBox>("DesignAreaNameTextBox")!.IsFocused);
        Assert.NotEmpty(dialog.GetVisualDescendants().OfType<ScrollViewer>());
        Assert.Equal(520, dialog.MinWidth);
        Assert.Equal(520, dialog.MinHeight);

        viewModel.CatalogSetup.PlaceholderName = "Sleeve";
        Assert.True(viewModel.CatalogSetup.HasMeaningfulDesignAreaDraft);
        HeadlessWindowExtensions.KeyPress(dialog, Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, string.Empty);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        dialog.UpdateLayout();

        Assert.True(dialog.IsVisible);
        Assert.True(viewModel.CatalogSetup.IsDesignAreaDiscardConfirmationVisible);
        Assert.True(dialog.FindControl<Button>("KeepEditingButton")!.IsFocused);

        viewModel.CatalogSetup.KeepEditingDesignAreaCommand.Execute(null);
        Assert.True(dialog.IsVisible);
        Assert.Equal("Sleeve", viewModel.CatalogSetup.PlaceholderName);

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.True(viewModel.CatalogSetup.IsDesignAreaDiscardConfirmationVisible);
        viewModel.CatalogSetup.ConfirmDiscardDesignAreaCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Empty(window.OwnedWindows.OfType<DesignAreaEditorWindow>());
        Assert.False(viewModel.CatalogSetup.IsAddingPlaceholder);
        Assert.True(add.IsFocused);
        window.Close();
    }

    [AvaloniaFact]
    public void DesignAreaEditor_IgnoresRequestsAfterEditorCloses()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenDesignAreaManagementCommand.Execute(null);

        window.Close();

        viewModel.CatalogSetup!.StartAddPlaceholderCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.False(viewModel.CatalogSetup.IsAddingPlaceholder);
        Assert.Empty(window.OwnedWindows.OfType<DesignAreaEditorWindow>());
    }

    [AvaloniaFact]
    public void DesignAreaManagement_EditDialogPopulatesSavesAndReturnsFocus()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenDesignAreaManagementCommand.Execute(null);
        window.UpdateLayout();

        var card = Assert.Single(viewModel.CatalogSetup!.DesignAreaCards);
        var edit = window.GetVisualDescendants().OfType<Button>()
            .Single(button => IsEffectivelyVisible(button)
                && string.Equals(button.Content as string, "Edit", StringComparison.Ordinal)
                && button.DataContext is DesignAreaCardViewModel value
                && value.Id == card.Id);
        edit.Command!.Execute(edit.CommandParameter);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var dialog = Assert.Single(window.OwnedWindows.OfType<DesignAreaEditorWindow>());
        dialog.UpdateLayout();
        Assert.Equal("Edit Design Area", dialog.Title);
        Assert.True(viewModel.CatalogSetup.IsEditingDesignArea);
        Assert.Equal(card.Id, viewModel.CatalogSetup.SelectedPlaceholderId);
        Assert.Equal("Front", viewModel.CatalogSetup.PlaceholderName);
        Assert.Equal("front", viewModel.CatalogSetup.PlaceholderPosition);
        Assert.Equal("DTG", viewModel.CatalogSetup.PlaceholderDecorationMethod);
        Assert.Equal("4500", viewModel.CatalogSetup.PlaceholderWidth);
        Assert.Equal("5400", viewModel.CatalogSetup.PlaceholderHeight);
        Assert.False(viewModel.CatalogSetup.HasMeaningfulDesignAreaDraft);

        viewModel.CatalogSetup.PlaceholderName = "Front updated";
        Assert.True(viewModel.CatalogSetup.HasMeaningfulDesignAreaDraft);
        var save = FindButton(dialog, "Save design area")!;
        Assert.True(save.Command!.CanExecute(save.CommandParameter));
        save.Command.Execute(save.CommandParameter);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.Empty(window.OwnedWindows.OfType<DesignAreaEditorWindow>());
        Assert.Equal("Front updated", Assert.Single(viewModel.CatalogSetup.DesignAreaCards).Name);
        var restoredEdit = window.GetVisualDescendants().OfType<Button>()
            .Single(button => string.Equals(button.Content as string, "Edit", StringComparison.Ordinal)
                && button.DataContext is DesignAreaCardViewModel value
                && value.Id == card.Id);
        Assert.True(restoredEdit.IsFocused);

        window.Close();
    }

    [AvaloniaFact]
    public async Task DesignAreaManagement_EditDialogCanClearPrimaryArtworkSelection()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true, primaryArtworkDesignArea: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenDesignAreaManagementCommand.Execute(null);
        window.UpdateLayout();

        var card = Assert.Single(viewModel.CatalogSetup!.DesignAreaCards);
        var edit = window.GetVisualDescendants().OfType<Button>()
            .Single(button => IsEffectivelyVisible(button)
                && string.Equals(button.Content as string, "Edit", StringComparison.Ordinal)
                && button.DataContext is DesignAreaCardViewModel value
                && value.Id == card.Id);
        edit.Command!.Execute(edit.CommandParameter);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var dialog = Assert.Single(window.OwnedWindows.OfType<DesignAreaEditorWindow>());
        dialog.UpdateLayout();
        var primary = dialog.GetVisualDescendants().OfType<CheckBox>()
            .Single(checkBox => AutomationProperties.GetName(checkBox) == "Primary for artwork generation");
        Assert.True(primary.IsChecked);

        primary.IsChecked = false;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.False(viewModel.CatalogSetup.PlaceholderPrimaryForArtworkGeneration);

        var save = FindButton(dialog, "Save design area")!;
        Assert.True(save.Command!.CanExecute(save.CommandParameter));
        save.Command.Execute(save.CommandParameter);
        await WaitForAsync(() => window.OwnedWindows.OfType<DesignAreaEditorWindow>().Any() == false);
        window.UpdateLayout();

        Assert.Null(viewModel.CatalogSetup.SelectedOffering!.PrimaryArtworkDesignAreaId);
        Assert.False(Assert.Single(viewModel.CatalogSetup.DesignAreaCards).IsPrimaryForArtworkGeneration);

        window.Close();
    }

    [AvaloniaFact]
    public void SaveMockupTemplateButton_ShowsFullLabelWithoutClipping()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();
        viewModel.CatalogSetup.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        dialog.UpdateLayout();

        var saveButton = FindButton(dialog, "Save Mockup Template");
        Assert.NotNull(saveButton);

        var textBlock = saveButton!.GetVisualDescendants().OfType<TextBlock>()
            .FirstOrDefault(tb => tb.Text == "Save Mockup Template");
        Assert.NotNull(textBlock);
        Assert.True(textBlock!.Bounds.Width <= saveButton.Bounds.Width + 0.5,
            $"The label '{textBlock.Text}' (width {textBlock.Bounds.Width}) must fit inside the button (width {saveButton.Bounds.Width}).");

        Assert.True(saveButton.Bounds.Width > 104,
            $"Button width ({saveButton.Bounds.Width}) should exceed the old fixed 104px constraint.");
        Assert.Equal("Save Mockup Template", saveButton.Content as string);
        Assert.NotNull(FindButton(dialog, "Cancel"));

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void MockupTemplateTable_PreservesBlockedGuidanceWhenOfferingHasNoDesignAreas()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: false);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();

        AssertEffectivelyVisible(window, "Catalog.MockupTemplateList");
        Assert.Empty(Assert.IsType<InMemoryDataProvider<MockupTemplateCardViewModel>>(
            window.FindControl<VirtualDataGrid>("MockupTemplateGrid")!.ItemsSource));
        var visibleText = string.Join(" ", window.GetVisualDescendants().OfType<TextBlock>()
            .Where(IsEffectivelyVisible).Select(text => text.Text));
        Assert.Contains("Create a Design Area", visibleText);
        Assert.True(IsEffectivelyVisible(FindButton(window, "Manage Design Areas")!));

        window.Close();
    }

    [AvaloniaFact]
    public async Task MockupTemplateTable_SearchesRefreshesAndRetainsFullSummaryText()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();

        var grid = window.FindControl<VirtualDataGrid>("MockupTemplateGrid")!;
        var search = window.FindControl<TextBox>("MockupTemplateSearchBox")!;
        var catalog = viewModel.CatalogSetup!;
        var provider = Assert.IsType<InMemoryDataProvider<MockupTemplateCardViewModel>>(grid.ItemsSource);
        var firstCard = Assert.Single(catalog.MockupTemplateCards);
        var longCard = new MockupTemplateCardViewModel(
            Guid.NewGuid(),
            "Winter collection front mockup",
            "Front panel with extended placement guidance",
            "Colors: Matte Black / Heather Gray / Natural White",
            "12 compatible Variants",
            14,
            "Ready for use");
        catalog.MockupTemplateCards.Add(longCard);

        await HeadlessUiWait.UntilAsync(() => provider.Count == 2, "both active template rows render");
        window.UpdateLayout();
        var rows = grid.GetVisualDescendants().OfType<VirtualDataRow>().OrderBy(row => row.Index).ToArray();
        Assert.Equal(2, rows.Length);
        Assert.Equal(firstCard.Id, Assert.IsType<MockupTemplateCardViewModel>(rows[0].DataContext).Id);
        Assert.Equal(longCard.Id, Assert.IsType<MockupTemplateCardViewModel>(rows[1].DataContext).Id);
        Assert.Equal(5, rows[0].Cells.Count);
        Assert.Equal(5, rows[1].Cells.Count);
        Assert.All(Enumerable.Range(0, 5), column =>
        {
            Assert.Equal(rows[0].Cells[column].Bounds.X, rows[1].Cells[column].Bounds.X, 0.5);
            Assert.Equal(rows[0].Cells[column].Bounds.Width, rows[1].Cells[column].Bounds.Width, 0.5);
        });

        var longValues = new[]
        {
            longCard.Name,
            longCard.TargetDesignArea,
            longCard.ColorSummary,
            longCard.VariantSummary,
            longCard.RevisionSummary
        };
        var longTexts = rows[1].Cells.Select(cell => Assert.Single(cell.GetVisualDescendants().OfType<TextBlock>())).ToArray();
        for (var column = 0; column < longValues.Length; column++)
        {
            Assert.Equal(longValues[column], AutomationProperties.GetName(longTexts[column]));
            Assert.Equal(longValues[column], ToolTip.GetTip(longTexts[column]));
        }
        var longText = longTexts[2];
        ClickControl(window, longText);
        await HeadlessUiWait.UntilAsync(() => catalog.SelectedMockupTemplateCard?.Id == longCard.Id, "pointer selection activates the clicked template row");
        Assert.True(grid.Focus());
        Assert.True(grid.IsFocused);
        var up = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Up };
        grid.RaiseEvent(up);
        Assert.True(up.Handled);
        await HeadlessUiWait.UntilAsync(() => catalog.SelectedMockupTemplateCard?.Id == firstCard.Id, "keyboard navigation selects the previous template row");
        grid.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Down });
        await HeadlessUiWait.UntilAsync(() => catalog.SelectedMockupTemplateCard?.Id == longCard.Id, "keyboard navigation selects the next template row");
        window.UpdateLayout();
        var details = AssertEffectivelyVisible(window, "Catalog.SelectedMockupTemplateDetails");
        var detailText = string.Join(" ", details.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text));
        Assert.Contains(longCard.Name, detailText);
        Assert.Contains(longCard.TargetDesignArea, detailText);
        Assert.Contains(longCard.ColorSummary, detailText);
        Assert.Contains(longCard.VariantSummary, detailText);
        Assert.Contains(longCard.RevisionSummary, detailText);

        search.Text = "extended placement";
        await HeadlessUiWait.UntilAsync(() => provider.Count == 1, "search filters to the matching Design Area");
        Assert.Equal(longCard.Id, Assert.IsType<MockupTemplateCardViewModel>(provider.Single()).Id);
        search.Text = "no matching template";
        await HeadlessUiWait.UntilAsync(() => provider.Count == 0, "search removes nonmatching rows");
        Assert.False(grid.IsVisible);
        Assert.False(catalog.HasSelectedMockupTemplateCard);
        Assert.True(IsEffectivelyVisible(window.GetVisualDescendants().OfType<TextBlock>()
            .Single(text => AutomationProperties.GetAutomationId(text) == "Catalog.MockupTemplateNoSearchResults")));
        Assert.Equal("no matching template", catalog.MockupTemplateSearchText);

        search.Text = "   ";
        await HeadlessUiWait.UntilAsync(() => provider.Count == 2, "clearing search restores all active rows");
        Assert.True(grid.IsVisible);
        viewModel.BackToOfferingOverviewCommand.Execute(null);
        Assert.Equal(string.Empty, catalog.MockupTemplateSearchText);

        window.Close();
    }

    [AvaloniaFact]
    public async Task MockupTemplateTable_RowActionsAndArchiveConfirmationSupportPointerAndKeyboard()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();

        var catalog = viewModel.CatalogSetup!;
        var card = Assert.Single(catalog.MockupTemplateCards);
        var grid = window.FindControl<VirtualDataGrid>("MockupTemplateGrid")!;
        await HeadlessUiWait.UntilAsync(() => grid.GetVisualDescendants().OfType<VirtualDataRow>().Any(), "the template row renders");
        var rowText = Assert.Single(grid.GetVisualDescendants().OfType<VirtualDataRow>()
            .SelectMany(row => row.Cells)
            .SelectMany(cell => cell.GetVisualDescendants().OfType<TextBlock>())
            , text => text.Text == card.Name);
        ClickControl(window, rowText);
        await HeadlessUiWait.UntilAsync(() => catalog.SelectedMockupTemplateCard?.Id == card.Id, "pointer selection activates the template row");
        window.UpdateLayout();
        Assert.Same(card, catalog.SelectedMockupTemplateCard);
        var edit = window.GetVisualDescendants().OfType<Button>()
            .Single(button => AutomationProperties.GetName(button) == $"Edit {card.Name}");
        var duplicate = window.GetVisualDescendants().OfType<Button>()
            .Single(button => AutomationProperties.GetName(button) == $"Duplicate {card.Name}");
        var archive = window.GetVisualDescendants().OfType<Button>()
            .Single(button => AutomationProperties.GetName(button) == $"Archive {card.Name}");
        Assert.True(edit.IsEnabled);
        Assert.True(duplicate.IsEnabled);
        Assert.True(archive.IsEnabled);
        Assert.True(edit.IsTabStop);
        Assert.True(duplicate.IsTabStop);
        Assert.True(archive.IsTabStop);
        Assert.Same(catalog.EditTemplateCommand, edit.Command);
        Assert.Same(card, edit.CommandParameter);
        Assert.Same(catalog.DuplicateTemplateCommand, duplicate.Command);
        Assert.Same(catalog.ArchiveTemplateCommand, archive.Command);

        edit.BringIntoView();
        window.UpdateLayout();
        ClickControl(window, edit);
        await HeadlessUiWait.UntilAsync(() => window.OwnedWindows.OfType<MockupTemplateEditorWindow>().Any(), "Edit opens the focused template editor");
        Assert.Equal(card.Id, catalog.SelectedTemplateId);
        var editor = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        editor.Close();
        await HeadlessUiWait.UntilAsync(() => !editor.IsVisible, "template editor closes");

        var duplicateButton = window.GetVisualDescendants().OfType<Button>()
            .Single(button => AutomationProperties.GetName(button) == $"Duplicate {card.Name}");
        ClickControl(window, duplicateButton);
        await HeadlessUiWait.UntilAsync(() => window.OwnedWindows.OfType<MockupTemplateEditorWindow>().Any(), "Duplicate opens the focused template editor");
        await HeadlessUiWait.UntilAsync(() => catalog.Templates.Count == 2, "Duplicate creates a separate template identity");
        Assert.NotEqual(card.Id, catalog.SelectedTemplateId);
        var duplicateEditor = window.OwnedWindows.OfType<MockupTemplateEditorWindow>().Single(dialog => dialog.IsVisible);
        duplicateEditor.Close();
        await HeadlessUiWait.UntilAsync(() => !duplicateEditor.IsVisible, "duplicate editor closes");

        var originalTemplateText = grid.GetVisualDescendants().OfType<VirtualDataRow>()
            .SelectMany(row => row.Cells)
            .SelectMany(cell => cell.GetVisualDescendants().OfType<TextBlock>())
            .Single(text => text.Text == card.Name);
        ClickControl(window, originalTemplateText);
        await HeadlessUiWait.UntilAsync(() => catalog.SelectedMockupTemplateCard?.Id == card.Id, "pointer selection reactivates the original template row");
        window.UpdateLayout();

        archive = window.GetVisualDescendants().OfType<Button>()
            .Single(button => AutomationProperties.GetName(button) == $"Archive {card.Name}");
        archive.BringIntoView();
        window.UpdateLayout();
        ClickControl(window, archive);
        await HeadlessUiWait.UntilAsync(() => window.OwnedWindows.OfType<MockupTemplateArchiveConfirmationWindow>().Any(), "Archive opens confirmation");
        var confirmation = Assert.Single(window.OwnedWindows.OfType<MockupTemplateArchiveConfirmationWindow>());
        Assert.Contains(card.Name, string.Join(" ", confirmation.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text)));
        Assert.True(confirmation.FindControl<Button>("CancelButton")!.IsFocused);
        HeadlessWindowExtensions.KeyPress(confirmation, Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, string.Empty);
        await HeadlessUiWait.UntilAsync(() => !confirmation.IsVisible, "Escape cancels archive confirmation");
        Assert.False(catalog.Templates.Single(value => value.Id == card.Id).IsArchived);
        Assert.True(window.GetVisualDescendants().OfType<Button>().Single(button =>
            button.CommandParameter is MockupTemplateCardViewModel row && row.Id == card.Id
            && (AutomationProperties.GetName(button)?.StartsWith("Archive ", StringComparison.Ordinal) ?? false)).IsFocused);

        archive = window.GetVisualDescendants().OfType<Button>()
            .Single(button => AutomationProperties.GetName(button) == $"Archive {card.Name}");
        archive.BringIntoView();
        window.UpdateLayout();
        ClickControl(window, archive);
        await HeadlessUiWait.UntilAsync(() => window.OwnedWindows.OfType<MockupTemplateArchiveConfirmationWindow>().Any(), "Archive can be confirmed after cancellation");
        confirmation = Assert.Single(window.OwnedWindows.OfType<MockupTemplateArchiveConfirmationWindow>());
        var confirm = confirmation.GetVisualDescendants().OfType<Button>()
            .Single(button => AutomationProperties.GetName(button) == "Confirm Mockup Template archive");
        ClickControl(confirmation, confirm);
        await HeadlessUiWait.UntilAsync(() => catalog.Templates.Single(value => value.Id == card.Id).IsArchived, "confirmation soft-archives the requested template");
        Assert.Equal(2, catalog.Templates.Count);
        Assert.Single(catalog.MockupTemplateCards);
        Assert.True(window.FindControl<TextBox>("MockupTemplateSearchBox")!.IsFocused);

        window.Close();
    }

    [AvaloniaFact]
    public void MockupTemplateManagement_UsesListOnlySurfaceAndGuardedAddDialog()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();

        var list = AssertEffectivelyVisible(window, "Catalog.MockupTemplateList");
        Assert.True(list.Bounds.Width > 500, "The Mockup Template collection should use the full management width.");
        Assert.Empty(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<Control>(), control =>
            AutomationProperties.GetAutomationId(control) is "Catalog.MockupPreviewRegion" or "Catalog.MockupConfigurationRegion");

        var add = window.FindControl<Button>("AddMockupTemplateButton")!;
        add.Command!.Execute(add.CommandParameter);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        dialog.UpdateLayout();
        Assert.Equal("Add Mockup Template", dialog.Title);
        Assert.Equal(window, dialog.Owner);
        Assert.True(viewModel.CatalogSetup!.IsAddingTemplate);
        Assert.False(viewModel.CatalogSetup.IsEditingMockupTemplate);
        Assert.False(viewModel.CatalogSetup.HasMeaningfulMockupTemplateDraft);
        Assert.True(dialog.FindControl<TextBox>("TemplateNameTextBox")!.IsFocused);
        Assert.NotEmpty(dialog.GetVisualDescendants().OfType<ScrollViewer>());
        Assert.Equal(700, dialog.MinWidth);
        Assert.Equal(620, dialog.MinHeight);
        Assert.DoesNotContain(dialog.GetVisualDescendants().OfType<Control>(), control =>
            AutomationProperties.GetAutomationId(control) is "Catalog.MockupPreviewRegion" or "Catalog.MockupConfigurationRegion");
        Assert.Contains(dialog.GetVisualDescendants().OfType<TextBlock>(), text =>
            IsEffectivelyVisible(text) && text.Text == "No source images uploaded yet. Upload an image to begin.");

        viewModel.CatalogSetup.TemplateName = "Front navy";
        HeadlessWindowExtensions.KeyPress(dialog, Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, string.Empty);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        dialog.UpdateLayout();

        Assert.True(dialog.IsVisible);
        Assert.True(viewModel.CatalogSetup.IsMockupTemplateDiscardConfirmationVisible);
        Assert.True(dialog.FindControl<Button>("KeepEditingButton")!.IsFocused);

        viewModel.CatalogSetup.KeepEditingMockupTemplateCommand.Execute(null);
        Assert.Equal("Front navy", viewModel.CatalogSetup.TemplateName);
        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.True(viewModel.CatalogSetup.IsMockupTemplateDiscardConfirmationVisible);
        viewModel.CatalogSetup.ConfirmDiscardMockupTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Empty(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        Assert.False(viewModel.CatalogSetup.IsAddingTemplate);
        Assert.True(add.IsFocused);
        window.Close();
    }

    [AvaloniaFact]
    public async Task MockupCoveragePanel_ExposesGroupingExemplarAndAccessibleActions()
    {
        var plan = new MockupTemplateCoveragePlan(
            Guid.NewGuid(),
            Guid.NewGuid(),
            MockupTemplateCoverageGroupingStrategy.ColorFirst,
            "context",
            [new("black", MockupTemplateCoverageStatus.Missing, [Guid.NewGuid()], ["Black / S"], [], [], "Assign a source image.")],
            [],
            true);
        var sourceImageService = new HeadlessSourceImageService(new MockupTemplateSourceState([], [], false, CoveragePlan: plan));
        var window = CreateEditorWindow(
            includeNormalizedCatalog: true,
            useFixedProviderOffering: true,
            includeOfferingOptions: true,
            sourceImages: sourceImageService,
            filePicker: new DeterministicMockupSourceFilePicker(["planned.png"]),
            rasterImageMetadataReader: new FixedMockupRasterImageMetadataReader());
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        viewModel.CatalogSetup!.EditTemplateCommand.Execute(Assert.Single(viewModel.CatalogSetup.MockupTemplateCards));
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        await WaitForAsync(() => dialog.GetVisualDescendants().OfType<Control>().Any(control =>
            AutomationProperties.GetAutomationId(control) == "Catalog.MockupCoveragePanel" && IsEffectivelyVisible(control)));
        dialog.UpdateLayout();

        var panel = AssertEffectivelyVisible(dialog, "Catalog.MockupCoveragePanel");
        Assert.Contains(panel.GetVisualDescendants().OfType<TextBlock>(), text => text.Text?.Contains("Variants covered", StringComparison.Ordinal) == true);
        var coverageState = panel.GetVisualDescendants().OfType<TextBlock>().Single(text => AutomationProperties.GetName(text) == "Mockup coverage state");
        Assert.Equal("Coverage plan is stale", coverageState.Text);
        Assert.Contains(panel.GetVisualDescendants().OfType<TextBlock>(), text =>
            AutomationProperties.GetHelpText(text)?.Contains("current mockup coverage state", StringComparison.Ordinal) == true);
        var grouping = panel.GetVisualDescendants().OfType<ComboBox>().Single(control => AutomationProperties.GetName(control) == "Coverage grouping strategy");
        var exemplar = panel.GetVisualDescendants().OfType<ComboBox>().Single(control => AutomationProperties.GetName(control) == "Coverage exemplar");
        Assert.True(grouping.IsEnabled);
        Assert.True(exemplar.IsEnabled);
        Assert.Contains(panel.GetVisualDescendants().OfType<Button>(), button => AutomationProperties.GetName(button) == "Refresh mockup coverage plan");
        var addImage = panel.GetVisualDescendants().OfType<Button>().Single(button =>
            AutomationProperties.GetName(button) == "Add mockup image for coverage requirement");

        var catalog = viewModel.CatalogSetup!;
        catalog.FilePicker = new DeterministicMockupSourceFilePicker(["planned.png"]);
        var activeVariantIds = catalog.SelectedPlaceholder!.VariantIds
            .Where(id => catalog.AvailableVariants.Any(variant => variant.Id == id))
            .ToArray();
        var activeOptionValueIds = catalog.AvailableVariants
            .Where(variant => activeVariantIds.Contains(variant.Id))
            .SelectMany(variant => variant.OptionValueIds)
            .Distinct()
            .ToArray();
        var context = new MockupTemplateCoverageContext(
            catalog.SelectedTemplate!.Id,
            catalog.SelectedPlaceholder.Id,
            activeVariantIds,
            activeOptionValueIds);
        sourceImageService.PlannedCoverage = plan with
        {
            TemplateId = catalog.SelectedTemplate.Id,
            TargetDesignAreaId = catalog.SelectedPlaceholder.Id,
            ContextFingerprint = context.Fingerprint
        };
        var refresh = Assert.IsType<AsyncRelayCommand>(catalog.GenerateCoveragePlanCommand);
        refresh.Execute(null);
        await refresh.ExecutionTask!;
        dialog.UpdateLayout();
        Assert.False(catalog.IsCoveragePlanStale);

        addImage = panel.GetVisualDescendants().OfType<Button>().Single(button =>
            AutomationProperties.GetName(button) == "Add mockup image for coverage requirement");
        Assert.NotNull(addImage.Command);
        Assert.True(addImage.Command!.CanExecute(addImage.CommandParameter));
        addImage.Command.Execute(addImage.CommandParameter);
        var browse = Assert.IsType<AsyncRelayCommand>(catalog.BrowseLocalSourceCommand);
        await browse.ExecutionTask!;
        await WaitForAsync(() => catalog.LocalSourceDrafts.Any(draft => draft.Path == "planned.png"));
        Assert.Equal("planned.png", catalog.SelectedLocalSource?.Path);

        dialog.Width = dialog.MinWidth;
        dialog.UpdateLayout();
        Assert.True(panel.Bounds.Width <= dialog.Bounds.Width + 0.5,
            "The coverage panel should remain within the supported narrow editor width.");

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void MockupTemplateRequest_WhenStoreEditorIsNotVisible_DoesNotRegisterOrphanedDialog()
    {
        var window = CreateEditorWindow(
            includeNormalizedCatalog: true,
            useFixedProviderOffering: true,
            includeOfferingOptions: true,
            showWindow: false);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        var geometryStore = new RecordingGeometryStore();
        window.GeometryStore = geometryStore;

        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        viewModel.CatalogSetup!.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Empty(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        Assert.False(viewModel.CatalogSetup.IsAddingTemplate);
        Assert.DoesNotContain(WindowLayoutKeys.MockupTemplateEditor, geometryStore.WindowGeometry.Keys);
    }

    [AvaloniaFact]
    public void MockupTemplateDialog_AllowsNamedDraftWithoutDesignAreasOrProvider()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: false, includeOfferingOptions: false);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();

        var add = window.FindControl<Button>("AddMockupTemplateButton")!;
        Assert.True(add.Command!.CanExecute(add.CommandParameter));
        add.Command.Execute(add.CommandParameter);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        viewModel.CatalogSetup!.TemplateName = "Manual draft";
        dialog.UpdateLayout();

        Assert.Empty(viewModel.CatalogSetup.AvailablePlaceholders);
        Assert.False(viewModel.CatalogSetup.HasSelectedProviderMockup);
        Assert.Equal("Draft", viewModel.CatalogSetup.MockupTemplateLifecycleLabel);
        Assert.True(dialog.FindControl<Button>("SaveMockupTemplateButton")!.IsEnabled);
        Assert.Contains(dialog.GetVisualDescendants().OfType<TextBlock>(), text =>
            IsEffectivelyVisible(text) && text.Text?.Contains("image", StringComparison.OrdinalIgnoreCase) == true);

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public async Task MockupTemplateManagement_EditDialogPopulatesAndReturnsFocusOnCancel()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();

        var card = Assert.Single(viewModel.CatalogSetup!.MockupTemplateCards);
        var row = Assert.Single(window.FindControl<VirtualDataGrid>("MockupTemplateGrid")!
            .GetVisualDescendants().OfType<VirtualDataRow>());
        var rowText = row.Cells.SelectMany(cell => cell.GetVisualDescendants().OfType<TextBlock>())
            .First(text => text.Text == card.Name);
        ClickControl(window, rowText);
        await HeadlessUiWait.UntilAsync(() => viewModel.CatalogSetup.SelectedMockupTemplateCard?.Id == card.Id,
            "pointer selection activates the template row");
        var edit = window.GetVisualDescendants().OfType<Button>()
            .Single(button => button.CommandParameter is MockupTemplateCardViewModel value
                && value.Id == card.Id
                && ReferenceEquals(button.Command, viewModel.CatalogSetup.EditTemplateCommand));
        edit.Command!.Execute(edit.CommandParameter);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        dialog.UpdateLayout();
        Assert.Equal("Edit Mockup Template", dialog.Title);
        Assert.Equal(card.Id, viewModel.CatalogSetup.SelectedTemplateId);
        Assert.Equal("Front black", viewModel.CatalogSetup.TemplateName);
        Assert.Equal("Front", viewModel.CatalogSetup.SelectedPlaceholder!.Name);
        Assert.Equal(250, viewModel.CatalogSetup.MappingX, 1);
        Assert.Equal(200, viewModel.CatalogSetup.MappingY, 1);
        Assert.False(viewModel.CatalogSetup.HasMeaningfulMockupTemplateDraft);

        FindButton(dialog, "Cancel")!.Command!.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.Empty(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        Assert.False(viewModel.CatalogSetup.IsAddingTemplate);
        Assert.True(edit.IsFocused);
        window.Close();
    }

    [AvaloniaFact]
    public void MappingFields_HavePersistentLabelsAndAccessibleNamesForSelectedSource()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;

        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();
        window.UpdateLayout();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        viewModel.CatalogSetup.EditTemplateCommand.Execute(Assert.Single(viewModel.CatalogSetup.MockupTemplateCards));
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        dialog.UpdateLayout();

        var draft = new LocalMockupSourceDraftViewModel(
            "front-black.png",
            [],
            mapping: new MockupImageSpaceMapping(1000, 1000, 100, 100, 500, 600),
            imageWidth: 1000,
            imageHeight: 1000);
        viewModel.CatalogSetup.LocalSourceDrafts.Add(draft);
        viewModel.CatalogSetup.SelectLocalSourceCommand.Execute(draft);
        dialog.UpdateLayout();

        var configRegion = AssertEffectivelyVisible(dialog, "Catalog.MockupSelectedImageEditor");

        // Find mapping TextBoxes by accessible name
        var mappingX = configRegion.GetVisualDescendants().OfType<TextBox>()
            .Single(tb => AutomationProperties.GetName(tb) == "X");
        var mappingY = configRegion.GetVisualDescendants().OfType<TextBox>()
            .Single(tb => AutomationProperties.GetName(tb) == "Y");
        var mappingWidth = configRegion.GetVisualDescendants().OfType<TextBox>()
            .Single(tb => AutomationProperties.GetName(tb) == "Width");
        var mappingHeight = configRegion.GetVisualDescendants().OfType<TextBox>()
            .Single(tb => AutomationProperties.GetName(tb) == "Height");

        // Fields contain values (non-empty) — identification does not rely on placeholders
        Assert.False(string.IsNullOrEmpty(mappingX.Text), "MappingX should have a value.");
        Assert.False(string.IsNullOrEmpty(mappingY.Text), "MappingY should have a value.");
        Assert.False(string.IsNullOrEmpty(mappingWidth.Text), "MappingWidth should have a value.");
        Assert.False(string.IsNullOrEmpty(mappingHeight.Text), "MappingHeight should have a value.");

        // Persistent visible labels identify each field
        var labelTexts = configRegion.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(IsEffectivelyVisible)
            .Select(tb => tb.Text)
            .ToHashSet();
        Assert.Contains("X", labelTexts);
        Assert.Contains("Y", labelTexts);
        Assert.Contains("Width", labelTexts);
        Assert.Contains("Height", labelTexts);

        // Tab order: X before Y before Width before Height
        Assert.True(mappingX.Bounds.Left < mappingY.Bounds.Left,
            "X should be left of Y.");
        Assert.True(mappingY.Bounds.Top <= mappingWidth.Bounds.Top,
            "Y should be above or level with Width.");
        Assert.True(mappingWidth.Bounds.Left < mappingHeight.Bounds.Left,
            "Width should be left of Height.");

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void MockupSourceEditor_WithoutImageShowsUploadGuidanceAndNoPlacementEditor()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();
        viewModel.CatalogSetup!.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        dialog.UpdateLayout();

        var placementEditor = Assert.Single(dialog.GetVisualDescendants().OfType<MockupPlacementEditor>());
        Assert.False(IsEffectivelyVisible(placementEditor));
        Assert.Contains(dialog.GetVisualDescendants().OfType<TextBlock>(), text =>
            IsEffectivelyVisible(text) && text.Text == "No source images uploaded yet. Upload an image to begin.");
        Assert.Contains(dialog.GetVisualDescendants().OfType<Button>(), button =>
            IsEffectivelyVisible(button) && Equals(button.Content, "Upload images..."));

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void MockupSourceTable_ExposesUploadAndArchiveActions()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        viewModel.CatalogSetup!.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        dialog.UpdateLayout();

        var upload = dialog.GetVisualDescendants().OfType<Button>()
            .Single(button => IsEffectivelyVisible(button) && Equals(button.Content, "Upload images..."));
        Assert.True(upload.IsEnabled);
        Assert.Contains(dialog.GetVisualDescendants().OfType<Button>(), button =>
            IsEffectivelyVisible(button) && Equals(button.Content, "Archive selected"));

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void MockupSourceTable_ExposesAccessibleAiMetadataActionAndGatesItWithoutSelection()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        viewModel.CatalogSetup!.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        dialog.UpdateLayout();
        var action = dialog.GetVisualDescendants().OfType<Button>()
            .Single(button => Equals(button.Content, "Set up metadata with AI"));

        Assert.False(action.IsEnabled);
        Assert.Equal("Set up source image metadata with AI", AutomationProperties.GetName(action));
        Assert.Contains("General AI", AutomationProperties.GetHelpText(action), StringComparison.Ordinal);
        Assert.False(viewModel.CatalogSetup.AssistMockupSourceMetadataCommand.CanExecute(null));

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public async Task MockupSourceMetadataAction_ShowsBusyCancelAndKeepsDraftOnCancellation()
    {
        var assistance = new BlockingMockupMetadataAssistanceService();
        var window = CreateEditorWindow(
            includeNormalizedCatalog: true,
            useFixedProviderOffering: true,
            includeOfferingOptions: true,
            mockupSourceMetadataAssistance: assistance);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        viewModel.CatalogSetup!.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        var draft = new LocalMockupSourceDraftViewModel("front-black.png", []);
        viewModel.CatalogSetup.LocalSourceDrafts.Add(draft);
        viewModel.CatalogSetup.SelectLocalSourceCommand.Execute(draft);
        dialog.UpdateLayout();
        var action = dialog.GetVisualDescendants().OfType<Button>()
            .Single(button => Equals(button.Content, "Set up metadata with AI"));
        action.Command!.Execute(action.CommandParameter);
        await assistance.Started.Task.WaitAsync(TestContext.Current.CancellationToken);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        dialog.UpdateLayout();

        Assert.True(viewModel.CatalogSetup.IsMockupSourceMetadataAssistanceBusy);
        Assert.False(action.IsEnabled);
        var cancel = dialog.GetVisualDescendants().OfType<Button>()
            .Single(button => Equals(button.Content, "Cancel")
                && button.Command == viewModel.CatalogSetup.CancelMockupSourceMetadataCommand);
        Assert.True(IsEffectivelyVisible(cancel));

        viewModel.CatalogSetup.CancelMockupSourceMetadataCommand.Execute(null);
        var command = Assert.IsType<AsyncRelayCommand>(action.Command);
        await command.ExecutionTask!.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(viewModel.CatalogSetup.IsMockupSourceMetadataAssistanceBusy);
        Assert.Contains("cancelled", viewModel.CatalogSetup.MockupSourceMetadataAssistanceStatus, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(draft.OptionValueIds);

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void MockupSourceUploadButtonStagesMultipleRowsThroughRenderedAction()
    {
        var window = CreateEditorWindow(
            includeNormalizedCatalog: true,
            useFixedProviderOffering: true,
            includeOfferingOptions: true,
            sourceImages: new HeadlessSourceImageService(),
            rasterImageMetadataReader: new FixedMockupRasterImageMetadataReader());
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.CatalogSetup!.FilePicker = new DeterministicMockupSourceFilePicker(["front-black.png", "front-navy.jpg"]);
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        viewModel.CatalogSetup.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        dialog.UpdateLayout();
        var upload = dialog.GetVisualDescendants().OfType<Button>()
            .Single(button => IsEffectivelyVisible(button) && Equals(button.Content, "Upload images..."));

        upload.Focus();
        HeadlessWindowExtensions.KeyPress(dialog, Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, string.Empty);
        var command = Assert.IsType<AsyncRelayCommand>(upload.Command);
        Assert.NotNull(command.ExecutionTask);
        command.ExecutionTask!.GetAwaiter().GetResult();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        dialog.UpdateLayout();

        Assert.Equal(["front-black.png", "front-navy.jpg"], viewModel.CatalogSetup.LocalSourceDrafts.Select(value => value.Path));
        Assert.Same(viewModel.CatalogSetup.LocalSourceDrafts[0], viewModel.CatalogSetup.SelectedLocalSource);
        AssertEffectivelyVisible(dialog, "Catalog.MockupSelectedImageEditor");

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void MockupSourceTable_SortHeadingsRespondToPointerAndKeyboardWithAccessibleDirection()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        viewModel.CatalogSetup!.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        var alpha = new LocalMockupSourceDraftViewModel("alpha.png", []);
        var beta = new LocalMockupSourceDraftViewModel("beta.png", []);
        var zeta = new LocalMockupSourceDraftViewModel("zeta.png", []);
        alpha.UpdateMetadata([Guid.NewGuid()], new MockupImageSpaceMapping(100, 100, 0, 0, 50, 50), "Navy");
        beta.UpdateMetadata([Guid.NewGuid()], new MockupImageSpaceMapping(100, 100, 0, 0, 50, 50), "Black");
        viewModel.CatalogSetup.LocalSourceDrafts.Add(alpha);
        viewModel.CatalogSetup.LocalSourceDrafts.Add(beta);
        viewModel.CatalogSetup.LocalSourceDrafts.Add(zeta);
        dialog.UpdateLayout();

        var table = dialog.FindControl<VirtualDataGrid>("MockupSourceGrid")!;
        void AssertRows(params string[] names)
        {
            dialog.UpdateLayout();
            Assert.Equal(names, table.GetVisualDescendants().OfType<VirtualDataRow>()
                .Select(row => row.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.Classes.Contains("mockupTableFile"))?.Content as string)
                .Where(name => name is "alpha.png" or "beta.png" or "zeta.png"));
        }

        foreach (var (column, afterPointer, afterKeyboard) in new[]
        {
            ("File", new[] { "zeta.png", "beta.png", "alpha.png" }, new[] { "alpha.png", "beta.png", "zeta.png" }),
            ("Applicability", new[] { "zeta.png", "beta.png", "alpha.png" }, new[] { "alpha.png", "beta.png", "zeta.png" }),
            ("Status", new[] { "alpha.png", "beta.png", "zeta.png" }, new[] { "zeta.png", "alpha.png", "beta.png" })
        })
        {
            var heading = dialog.GetVisualDescendants().OfType<Button>()
                .Single(button => button.CommandParameter as string == column && button.Command == viewModel.CatalogSetup.SortLocalSourcesCommand);
            var center = heading.TranslatePoint(new Point(heading.Bounds.Width / 2, heading.Bounds.Height / 2), dialog) ?? default;
            HeadlessWindowExtensions.MouseDown(dialog, center, MouseButton.Left, RawInputModifiers.None);
            HeadlessWindowExtensions.MouseUp(dialog, center, MouseButton.Left, RawInputModifiers.None);
            AssertRows(afterPointer);
            var pointerSortIsAscending = column != "File";
            Assert.EndsWith(pointerSortIsAscending ? "sorted ascending" : "sorted descending", AutomationProperties.GetName(heading));
            Assert.EndsWith(pointerSortIsAscending ? "↑" : "↓", heading.Content as string);

            heading.Focus();
            Assert.True(heading.IsFocused);
            HeadlessWindowExtensions.KeyPress(dialog, Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, string.Empty);
            AssertRows(afterKeyboard);
            Assert.EndsWith(pointerSortIsAscending ? "sorted descending" : "sorted ascending", AutomationProperties.GetName(heading));
            Assert.EndsWith(pointerSortIsAscending ? "↓" : "↑", heading.Content as string);
        }
        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void MockupSourceTable_FiveRowsShareFullWidthSeparatorsAndSelectedRowTreatment()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        viewModel.CatalogSetup!.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        var sources = Enumerable.Range(1, 5)
            .Select(index => new LocalMockupSourceDraftViewModel($"source-{index}.png", []))
            .ToArray();
        const string longApplicability = "Black, White, Navy, Red, Green, XL, XXL, Front, Back, Sleeve";
        sources[0].ApplicabilitySummary = longApplicability;
        foreach (var source in sources) viewModel.CatalogSetup.LocalSourceDrafts.Add(source);
        viewModel.CatalogSetup.SelectLocalSourceCommand.Execute(sources[2]);
        viewModel.CatalogSetup.SortLocalSourcesCommand.Execute("File");
        viewModel.CatalogSetup.SortLocalSourcesCommand.Execute("File");
        dialog.UpdateLayout();

        dialog.Width = dialog.MinWidth;
        dialog.UpdateLayout();

        var table = Assert.IsType<Border>(dialog.FindControl<Border>("MockupSourceTableBorder"));
        var rows = dialog.GetVisualDescendants().OfType<VirtualDataRow>()
            .Where(row => row.DataContext is LocalMockupSourceDraftViewModel)
            .ToArray();
        Assert.Equal(5, rows.Length);
        Assert.Equal(new Thickness(1), table.BorderThickness);
        Assert.All(rows, row => Assert.Equal(rows[0].Bounds.Width, row.Bounds.Width, 1));
        Assert.True(rows[0].Bounds.Width > 0);
        var selectedRowCell = rows[2].GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("mockupGridRow"));
        Assert.Contains("selected", selectedRowCell.Classes);
        var alternateRowCell = rows[1].GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("mockupGridRow"));
        Assert.Contains("alternate", alternateRowCell.Classes);

        var statusHeading = dialog.GetVisualDescendants().OfType<Button>()
            .Single(button => button.CommandParameter as string == "Status"
                && button.Command == viewModel.CatalogSetup.SortLocalSourcesCommand);
        var actionHeading = dialog.GetVisualDescendants().OfType<TextBlock>()
            .Single(text => IsEffectivelyVisible(text) && text.Text == "Action");
        var statusCell = rows[0].GetVisualDescendants().OfType<TextBlock>()
            .First(text => AutomationProperties.GetName(text) == "Metadata assistance status");
        var applicabilityCell = rows[0].GetVisualDescendants().OfType<TextBlock>()
            .First(text => AutomationProperties.GetName(text) == "Applicability");
        var actionCell = rows[0].GetVisualDescendants().OfType<Button>()
            .Single(button => button.Content as string == "Archive");
        var statusHeadingPoint = statusHeading.TranslatePoint(new Point(0, 0), dialog)!.Value;
        var actionHeadingPoint = actionHeading.TranslatePoint(new Point(0, 0), dialog)!.Value;
        var statusCellPoint = statusCell.TranslatePoint(new Point(0, 0), dialog)!.Value;
        var actionCellPoint = actionCell.TranslatePoint(new Point(0, 0), dialog)!.Value;

        Assert.True(actionHeadingPoint.X >= statusHeadingPoint.X + statusHeading.Bounds.Width + 10,
            "Status and Action headings should remain visibly separate at the minimum dialog width.");
        // The row viewport can reserve a few pixels for its vertical scrollbar;
        // allow that gutter while still guarding against column drift.
        Assert.InRange(Math.Abs(statusHeadingPoint.X - statusCellPoint.X), 0, 10);
        Assert.InRange(Math.Abs(actionHeadingPoint.X - actionCellPoint.X), 0, 10);
        Assert.Equal(TextWrapping.NoWrap, applicabilityCell.TextWrapping);
        Assert.Equal(TextTrimming.CharacterEllipsis, applicabilityCell.TextTrimming);
        Assert.Equal(longApplicability, ToolTip.GetTip(applicabilityCell));
        Assert.Equal(longApplicability, AutomationProperties.GetHelpText(applicabilityCell));

        var fileButtons = rows.SelectMany(row => row.GetVisualDescendants().OfType<Button>())
            .Where(button => button.Classes.Contains("mockupTableFile"))
            .ToArray();
        Assert.Equal(5, fileButtons.Length);
        Assert.All(fileButtons, button => Assert.Equal(new Thickness(0), button.BorderThickness));
        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void MockupSourceGrid_PreviewWarningStaysVisibleAndExposesFullAccessibleText()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.BackToOfferingOverviewCommand.Execute(null);
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        viewModel.CatalogSetup!.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        const string warning = "Unsupported mockup image format.";
        var draft = new LocalMockupSourceDraftViewModel("warning.png", [], previewReadError: warning);
        viewModel.CatalogSetup.LocalSourceDrafts.Add(draft);
        dialog.UpdateLayout();

        var grid = dialog.FindControl<VirtualDataGrid>("MockupSourceGrid")!;
        var row = Assert.Single(grid.GetVisualDescendants().OfType<VirtualDataRow>());
        var warningGlyph = row.GetVisualDescendants().OfType<TextBlock>()
            .Single(text => AutomationProperties.GetName(text) == "Source image preview warning");

        Assert.Equal(32, row.Bounds.Height);
        Assert.True(IsEffectivelyVisible(warningGlyph));
        Assert.Equal("⚠", warningGlyph.Text);
        Assert.Equal(warning, ToolTip.GetTip(warningGlyph));
        Assert.Equal(warning, AutomationProperties.GetHelpText(warningGlyph));
        Assert.Contains(row.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Needs setup" && IsEffectivelyVisible(text));

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public async Task MockupSourceGrid_RefreshesProviderAndDetachesAcrossRebindAndClose()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.BackToOfferingOverviewCommand.Execute(null);
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        viewModel.CatalogSetup!.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        var catalog = viewModel.CatalogSetup;
        var drafts = Enumerable.Range(1, 40)
            .Select(index => new LocalMockupSourceDraftViewModel($"source-{index:D2}.png", []))
            .ToArray();
        foreach (var draft in drafts) catalog.LocalSourceDrafts.Add(draft);

        var grid = dialog.FindControl<VirtualDataGrid>("MockupSourceGrid")!;
        var provider = Assert.IsType<InMemoryDataProvider<LocalMockupSourceDraftViewModel>>(grid.ItemsSource);
        dialog.UpdateLayout();
        Assert.Equal(40, provider.Count);
        var initiallyRealizedRows = grid.GetVisualDescendants().OfType<VirtualDataRow>().Count();
        Assert.InRange(initiallyRealizedRows, 1, provider.Count - 1);
        var scrollViewer = Assert.Single(grid.GetVisualDescendants().OfType<ScrollViewer>());
        scrollViewer.ScrollToEnd();
        dialog.UpdateLayout();
        Assert.Contains(grid.GetVisualDescendants().OfType<VirtualDataRow>(), row => ReferenceEquals(row.DataContext, drafts[^1]));

        catalog.SortLocalSourcesCommand.Execute("File");
        catalog.SortLocalSourcesCommand.Execute("File");
        Assert.Same(drafts[0], provider[0]);
        catalog.RemoveLocalSourceCommand.Execute(drafts[0]);
        Assert.Equal(39, provider.Count);
        Assert.DoesNotContain(drafts[0], provider);

        var secondWindow = CreateEditorWindow(showWindow: false);
        var secondCatalog = ((StoreManagementViewModel)secondWindow.DataContext!).CatalogSetup!;
        var replacement = new LocalMockupSourceDraftViewModel("replacement.png", []);
        secondCatalog.LocalSourceDrafts.Add(replacement);
        dialog.DataContext = secondCatalog;
        await HeadlessUiWait.UntilAsync(() => provider.Count == 1, "grid replaces its snapshot after DataContext changes");
        Assert.Same(replacement, provider[0]);

        catalog.LocalSourceDrafts.Add(new LocalMockupSourceDraftViewModel("stale.png", []));
        Assert.Same(replacement, Assert.Single(provider));
        secondCatalog.LocalSourceDrafts.Add(new LocalMockupSourceDraftViewModel("current.png", []));
        await HeadlessUiWait.UntilAsync(() => provider.Count == 2, "grid follows only the replacement draft collection");

        dialog.Close();
        secondCatalog.LocalSourceDrafts.Add(new LocalMockupSourceDraftViewModel("after-close.png", []));
        Assert.Empty(provider);
        secondWindow.Close();
        window.Close();
    }

    [AvaloniaFact]
    public void MockupSourceGrid_ArchiveButtonDoesNotSelectItsRow()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.BackToOfferingOverviewCommand.Execute(null);
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        viewModel.CatalogSetup!.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        var catalog = viewModel.CatalogSetup;
        var archivedDraft = new LocalMockupSourceDraftViewModel("archive.png", []);
        var selectedDraft = new LocalMockupSourceDraftViewModel("selected.png", []);
        catalog.LocalSourceDrafts.Add(archivedDraft);
        catalog.LocalSourceDrafts.Add(selectedDraft);
        catalog.SelectLocalSourceCommand.Execute(selectedDraft);
        dialog.UpdateLayout();

        var grid = dialog.FindControl<VirtualDataGrid>("MockupSourceGrid")!;
        var row = grid.GetVisualDescendants().OfType<VirtualDataRow>()
            .Single(candidate => ReferenceEquals(candidate.DataContext, archivedDraft));
        var archive = row.GetVisualDescendants().OfType<Button>().Single(button => button.Content as string == "Archive");
        Assert.Null(archive.Command);
        Assert.Same(archivedDraft, archive.CommandParameter);
        Assert.True(catalog.RemoveLocalSourceCommand.CanExecute(archive.CommandParameter));
        var point = archive.TranslatePoint(new Point(archive.Bounds.Width / 2, archive.Bounds.Height / 2), dialog);
        Assert.NotNull(point);
        HeadlessWindowExtensions.MouseDown(dialog, point.Value, MouseButton.Left, RawInputModifiers.None);
        HeadlessWindowExtensions.MouseUp(dialog, point.Value, MouseButton.Left, RawInputModifiers.None);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.DoesNotContain(archivedDraft, catalog.LocalSourceDrafts);
        Assert.Contains(selectedDraft, catalog.LocalSourceDrafts);
        Assert.Same(selectedDraft, catalog.SelectedLocalSource);
        Assert.Equal([selectedDraft], catalog.SelectedLocalSources);

        dialog.UpdateLayout();
        var selectedArchive = dialog.GetVisualDescendants().OfType<Button>()
            .Single(button => button.Classes.Contains("mockupSourceArchive"));
        Assert.True(selectedArchive.Focus());
        HeadlessWindowExtensions.KeyPress(dialog, Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, string.Empty);
        Assert.Empty(catalog.LocalSourceDrafts);

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void MockupPreview_WithSelectedSourceSynchronizesPlacementRectangleAndMappingFields()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();
        viewModel.CatalogSetup!.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        dialog.UpdateLayout();

        var draft = new LocalMockupSourceDraftViewModel(
            "front-black.png",
            [],
            mapping: new MockupImageSpaceMapping(1000, 1000, 100, 100, 500, 600),
            imageWidth: 1000,
            imageHeight: 1000);
        viewModel.CatalogSetup.LocalSourceDrafts.Add(draft);
        viewModel.CatalogSetup.SelectLocalSourceCommand.Execute(draft);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        dialog.UpdateLayout();

        var editor = dialog.GetVisualDescendants().OfType<MockupPlacementEditor>().Single();
        Assert.True(IsEffectivelyVisible(editor));
        Assert.Equal(viewModel.CatalogSetup.MappingX, editor.PlacementX, 1);
        Assert.Equal(viewModel.CatalogSetup.MappingY, editor.PlacementY, 1);
        Assert.Equal(viewModel.CatalogSetup.MappingWidth, editor.PlacementWidth, 1);
        Assert.Equal(viewModel.CatalogSetup.MappingHeight, editor.PlacementHeight, 1);

        var enlargeButton = dialog.GetVisualDescendants().OfType<Button>()
            .Single(button => AutomationProperties.GetName(button) == "Open enlarged image placement editor");
        Assert.True(enlargeButton.Bounds.Right <= editor.Bounds.X + editor.ImageDisplayBounds.Right + 1);
        Assert.True(enlargeButton.Bounds.Bottom <= editor.Bounds.Y + editor.ImageDisplayBounds.Bottom + 1);

        editor.PlacementX = 333;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Equal(333, viewModel.CatalogSetup.MappingX, 1);
        Assert.True(viewModel.CatalogSetup.MappingX + viewModel.CatalogSetup.MappingWidth <= viewModel.CatalogSetup.MappingImageWidth);

        viewModel.CatalogSetup.MappingY = 412;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        dialog.UpdateLayout();
        Assert.Equal(412, editor.PlacementY, 1);

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void SelectedSourceEditor_ShowsMappingMetadata()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.BackToOfferingOverviewCommand.Execute(null);
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();
        window.UpdateLayout();

        var templateCard = Assert.Single(viewModel.CatalogSetup!.MockupTemplateCards);
        viewModel.CatalogSetup.EditTemplateCommand.Execute(templateCard);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        dialog.UpdateLayout();

        var draft = new LocalMockupSourceDraftViewModel(
            "front-black.png",
            [],
            mapping: new MockupImageSpaceMapping(1200, 1200, 100, 100, 600, 720),
            imageWidth: 1200,
            imageHeight: 1200);
        viewModel.CatalogSetup.LocalSourceDrafts.Add(draft);
        viewModel.CatalogSetup.SelectLocalSourceCommand.Execute(draft);
        dialog.UpdateLayout();

        var editor = AssertEffectivelyVisible(dialog, "Catalog.MockupSelectedImageEditor");
        Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Image and design placement");
        Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Image metadata");
        Assert.Equal("100", editor.GetVisualDescendants().OfType<TextBox>().Single(textBox => AutomationProperties.GetName(textBox) == "X").Text);
        Assert.Equal("600", editor.GetVisualDescendants().OfType<TextBox>().Single(textBox => AutomationProperties.GetName(textBox) == "Width").Text);

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void SelectedSourceEditor_IsAbsentUntilSourceIsSelected()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.BackToOfferingOverviewCommand.Execute(null);
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();
        window.UpdateLayout();

        viewModel.CatalogSetup!.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        dialog.UpdateLayout();

        Assert.False(viewModel.CatalogSetup.HasSelectedProviderMockup);
        var placementEditor = Assert.Single(dialog.GetVisualDescendants().OfType<MockupPlacementEditor>());
        Assert.False(IsEffectivelyVisible(placementEditor));
        Assert.Contains(dialog.GetVisualDescendants().OfType<TextBlock>(), text =>
            IsEffectivelyVisible(text) && text.Text == "No source images uploaded yet. Upload an image to begin.");

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void MockupSourceRow_SelectsFromCellsWhitespaceAndKeyboard_WithoutArchiving()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.BackToOfferingOverviewCommand.Execute(null);
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();
        window.UpdateLayout();

        viewModel.CatalogSetup!.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        var catalog = viewModel.CatalogSetup;
        var first = new LocalMockupSourceDraftViewModel("first.png", []);
        var second = new LocalMockupSourceDraftViewModel("second.png", []);
        catalog.LocalSourceDrafts.Add(first);
        catalog.LocalSourceDrafts.Add(second);
        catalog.SelectLocalSourceCommand.Execute(second);
        dialog.UpdateLayout();

        var row = dialog.GetVisualDescendants().OfType<VirtualDataRow>()
            .Single(candidate => ReferenceEquals(candidate.DataContext, first));
        var cells = row.GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains("mockupGridRow")).ToArray();
        var file = Assert.Single(row.GetVisualDescendants().OfType<Button>(), button => button.Classes.Contains("mockupTableFile"));
        var applicability = row.GetVisualDescendants().OfType<TextBlock>().Single(text => AutomationProperties.GetName(text) == "Applicability");
        var status = row.GetVisualDescendants().OfType<TextBlock>().Single(text => AutomationProperties.GetName(text) == "Metadata assistance status");
        Assert.Equal(4, cells.Length);

        void Click(Control control, Point point)
        {
            var position = control.TranslatePoint(point, dialog);
            Assert.NotNull(position);
            HeadlessWindowExtensions.MouseDown(dialog, position.Value, MouseButton.Left, RawInputModifiers.None);
            HeadlessWindowExtensions.MouseUp(dialog, position.Value, MouseButton.Left, RawInputModifiers.None);
        }

        foreach (var cell in new Control[] { file, applicability, status })
        {
            catalog.SelectLocalSourceCommand.Execute(second);
            Click(cell, new Point(cell.Bounds.Width / 2, cell.Bounds.Height / 2));
            Assert.Same(first, catalog.SelectedLocalSource);
            Assert.All(cells, border => Assert.Contains("selected", border.Classes));
            Assert.Equal(2, catalog.LocalSourceDrafts.Count);
        }

        catalog.SelectLocalSourceCommand.Execute(second);
        Click(Assert.IsType<VirtualDataRow>(row), new Point(3, row.Bounds.Height / 2));
        Assert.Same(first, catalog.SelectedLocalSource);
        Assert.Equal(2, catalog.LocalSourceDrafts.Count);

        foreach (var (key, physicalKey) in new[] { (Key.Enter, PhysicalKey.Enter), (Key.Space, PhysicalKey.Space) })
        {
            catalog.SelectLocalSourceCommand.Execute(second);
            Assert.True(cells[0].Focus());
            HeadlessWindowExtensions.KeyPress(dialog, key, RawInputModifiers.None, physicalKey, string.Empty);
            Assert.Same(first, catalog.SelectedLocalSource);
            Assert.All(cells, border => Assert.Contains("selected", border.Classes));
        }

        Assert.Equal("Select source image first.png", AutomationProperties.GetName(cells[0]));
        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void MockupSourceTable_ModifierGesturesSelectRangeAndArchiveSelectedRows()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.BackToOfferingOverviewCommand.Execute(null);
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        viewModel.CatalogSetup!.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        var catalog = viewModel.CatalogSetup;
        var sources = Enumerable.Range(1, 4)
            .Select(index => new LocalMockupSourceDraftViewModel($"multi-{index}.png", []))
            .ToArray();
        foreach (var source in sources) catalog.LocalSourceDrafts.Add(source);
        catalog.SelectLocalSourceCommand.Execute(sources[0]);
        dialog.UpdateLayout();

        var rows = dialog.GetVisualDescendants().OfType<VirtualDataRow>()
            .Where(row => row.DataContext is LocalMockupSourceDraftViewModel)
            .OrderBy(row => row.TranslatePoint(new Point(0, 0), dialog)!.Value.Y)
            .ToArray();
        Assert.Equal(4, rows.Length);
        void ActivateWithKeyboard(VirtualDataRow row, RawInputModifiers modifiers)
        {
            var focusTarget = row.GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("mockupGridRow"));
            Assert.True(focusTarget.Focus());
            HeadlessWindowExtensions.KeyPress(dialog, Key.Enter, modifiers, PhysicalKey.Enter, string.Empty);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }

        ActivateWithKeyboard(rows[1], RawInputModifiers.Control);
        Assert.Equal([sources[0], sources[1]], catalog.SelectedLocalSources);
        Assert.Same(sources[1], catalog.SelectedLocalSource);

        ActivateWithKeyboard(rows[2], RawInputModifiers.Shift);
        Assert.Equal([sources[0], sources[1], sources[2]], catalog.SelectedLocalSources);
        Assert.Same(sources[2], catalog.SelectedLocalSource);
        Assert.Equal("3 source images selected", catalog.LocalSourceSelectionSummary);

        var archive = dialog.GetVisualDescendants().OfType<Button>()
            .Single(button => (button.Content as string)?.StartsWith("Archive selected", StringComparison.Ordinal) == true);
        Assert.True(archive.IsEnabled);
        Assert.Equal("Archive selected (3)", archive.Content);
        var firstRowCell = rows[0].GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("mockupGridRow"));
        Assert.Equal("Selected: True", AutomationProperties.GetItemStatus(firstRowCell));
        Assert.Contains("Ctrl to toggle", AutomationProperties.GetHelpText(firstRowCell));

        archive.Command!.Execute(archive.CommandParameter);
        Assert.Equal([sources[3]], catalog.LocalSourceDrafts);
        Assert.Same(sources[3], catalog.SelectedLocalSource);

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void SelectedSourceEditor_ExposesKeepAspectRatioOption()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.BackToOfferingOverviewCommand.Execute(null);
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();
        window.UpdateLayout();

        viewModel.CatalogSetup!.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        dialog.UpdateLayout();

        viewModel.CatalogSetup.SelectedPlaceholder = viewModel.CatalogSetup.AvailablePlaceholders.Single();
        var draft = new LocalMockupSourceDraftViewModel(
            "front-black.png",
            [],
            mapping: new MockupImageSpaceMapping(1000, 1000, 100, 100, 500, 600),
            imageWidth: 1000,
            imageHeight: 1000);
        viewModel.CatalogSetup.LocalSourceDrafts.Add(draft);
        viewModel.CatalogSetup.SelectLocalSourceCommand.Execute(draft);
        dialog.UpdateLayout();

        var keepAspectRatio = dialog.GetVisualDescendants().OfType<CheckBox>()
            .Single(checkBox => IsEffectivelyVisible(checkBox) && AutomationProperties.GetName(checkBox) == "Keep aspect ratio");
        Assert.True(keepAspectRatio.IsChecked);
        Assert.True(keepAspectRatio.IsEnabled);

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void SelectedSourceEditor_LongColorListScrollsWithoutHidingDialogActions()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();
        viewModel.CatalogSetup!.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        dialog.Height = dialog.MinHeight;
        dialog.UpdateLayout();

        var catalog = viewModel.CatalogSetup;
        var color = Assert.Single(catalog.TemplateColorChoices);
        for (var index = 0; index < 40; index++)
        {
            var value = new OfferingOptionValue(
                Guid.NewGuid(),
                color.Value.OptionId,
                color.Value.OfferingId,
                $"Color {index + 2}",
                index + 1);
            catalog.TemplateColorChoices.Add(new OptionValueChoiceViewModel(value, $"Colors: {value.Value}"));
        }

        var source = new LocalMockupSourceDraftViewModel(
            "many-colors.png",
            [],
            mapping: new MockupImageSpaceMapping(1000, 1000, 100, 100, 500, 600),
            imageWidth: 1000,
            imageHeight: 1000);
        catalog.LocalSourceDrafts.Add(source);
        catalog.SelectLocalSourceCommand.Execute(source);
        dialog.UpdateLayout();

        var colorScrollViewer = dialog.FindControl<ScrollViewer>("ColorChoicesScrollViewer");
        Assert.NotNull(colorScrollViewer);
        Assert.Equal(ScrollBarVisibility.Auto, colorScrollViewer!.VerticalScrollBarVisibility);
        Assert.True(colorScrollViewer.Bounds.Height <= 240);
        Assert.True(colorScrollViewer.Extent.Height > colorScrollViewer.Bounds.Height);

        Assert.True(IsEffectivelyVisible(FindButton(dialog, "Save Mockup Template")!));
        Assert.True(IsEffectivelyVisible(FindButton(dialog, "Cancel")!));

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void MockupTemplateColorSearchFiltersChoicesAndShowsNoMatchGuidance()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenMockupTemplateManagementCommand.Execute(null);
        window.UpdateLayout();

        viewModel.CatalogSetup!.StartAddTemplateCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(window.OwnedWindows.OfType<MockupTemplateEditorWindow>());
        var catalog = viewModel.CatalogSetup;
        var black = Assert.Single(catalog.TemplateColorChoices);
        var forestGreen = new OfferingOptionValue(Guid.NewGuid(), black.Value.OptionId, black.Value.OfferingId, "Forest Green", 1);
        var lime = new OfferingOptionValue(Guid.NewGuid(), black.Value.OptionId, black.Value.OfferingId, "Lime", 2);
        catalog.TemplateColorChoices.Add(new OptionValueChoiceViewModel(forestGreen, "Colors: Forest Green"));
        catalog.TemplateColorChoices.Add(new OptionValueChoiceViewModel(lime, "Colors: Lime"));
        var source = new LocalMockupSourceDraftViewModel(
            "color-search.png",
            [],
            mapping: new MockupImageSpaceMapping(1000, 1000, 100, 100, 500, 600),
            imageWidth: 1000,
            imageHeight: 1000);
        catalog.LocalSourceDrafts.Add(source);
        catalog.SelectLocalSourceCommand.Execute(source);
        dialog.UpdateLayout();

        var search = AssertEffectivelyVisible(dialog, "Catalog.MockupColorSearch");
        var searchBox = Assert.IsType<TextBox>(search);
        Assert.Equal("Search Colors", searchBox.PlaceholderText);
        searchBox.Text = "lime";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        dialog.UpdateLayout();

        var colorScrollViewer = dialog.FindControl<ScrollViewer>("ColorChoicesScrollViewer");
        Assert.NotNull(colorScrollViewer);
        var visibleColorLabels = colorScrollViewer!.GetVisualDescendants()
            .OfType<CheckBox>()
            .Where(IsEffectivelyVisible)
            .Select(value => value.Content as string ?? string.Empty)
            .ToArray();
        Assert.Equal(["Colors: Lime"], visibleColorLabels);
        Assert.Equal("lime", catalog.TemplateColorSearchText);

        searchBox.Text = "unavailable";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        dialog.UpdateLayout();
        var noResults = AssertEffectivelyVisible(dialog, "Catalog.MockupColorSearchNoResults");
        Assert.Contains("No Colors match", (noResults as TextBlock)?.Text ?? string.Empty, StringComparison.Ordinal);
        Assert.True(searchBox.IsEnabled);

        searchBox.Text = string.Empty;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        dialog.UpdateLayout();
        Assert.Equal(3, colorScrollViewer.GetVisualDescendants().OfType<CheckBox>().Count(IsEffectivelyVisible));

        dialog.Close();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.Close();
    }

    [AvaloniaFact]
    public void DesignAreaArchiveCommand_OpensConfirmationWithoutMutationAndCancelRestoresFocus()
    {
        var window = CreateEditorWindow(includeNormalizedCatalog: true, useFixedProviderOffering: true, includeOfferingOptions: true);
        var viewModel = (StoreManagementViewModel)window.DataContext!;
        viewModel.SelectProductsTabCommand.Execute(null);
        viewModel.OpenProductDetailCommand.Execute(Assert.Single(viewModel.Products));
        viewModel.OpenOfferingDetailCommand.Execute(Assert.Single(viewModel.SelectedProduct!.Offerings));
        viewModel.OpenDesignAreaManagementCommand.Execute(null);
        window.UpdateLayout();
        window.UpdateLayout();

        var archiveButton = FindButton(window, "Archive");
        Assert.NotNull(archiveButton);
        archiveButton!.Focus();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.True(archiveButton.IsFocused);

        archiveButton.Command!.Execute(archiveButton.CommandParameter);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.True(viewModel.CatalogSetup!.IsDesignAreaArchiveConfirmationVisible);
        Assert.Equal("Front", viewModel.CatalogSetup.PendingDesignAreaArchiveName);
        Assert.Single(viewModel.CatalogSetup.DesignAreaCards);
        Assert.False(viewModel.CatalogSetup.HasError);

        var dialog = Assert.Single(window.OwnedWindows.OfType<DesignAreaArchiveConfirmationWindow>());
        var message = dialog.GetVisualDescendants().OfType<TextBlock>()
            .Single(t => t.Text?.Contains("Front", StringComparison.Ordinal) == true);
        Assert.Contains("Front", message.Text, StringComparison.Ordinal);
        Assert.NotNull(dialog.FindControl<Button>("CancelButton"));
        Assert.NotNull(dialog.GetVisualDescendants().OfType<Button>().Single(b => (b.Content as string) == "Archive design area"));

        dialog.Close(false);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.False(viewModel.CatalogSetup.IsDesignAreaArchiveConfirmationVisible);
        Assert.Single(viewModel.CatalogSetup.DesignAreaCards);
        Assert.False(viewModel.CatalogSetup.HasError);
        Assert.True(archiveButton.IsFocused);

        window.Close();
    }

    [AvaloniaFact]
    public void DesignAreaArchiveConfirmationDialog_ShowsTargetNameFocusesCancelAndDismissesOnEscape()
    {
        var catalog = CreateStandaloneCatalogWithPendingDesignAreaArchive();
        Assert.True(catalog.IsDesignAreaArchiveConfirmationVisible);
        Assert.Equal("Front", catalog.PendingDesignAreaArchiveName);

        var dialog = new DesignAreaArchiveConfirmationWindow { DataContext = catalog };
        try
        {
            dialog.Show();
            dialog.UpdateLayout();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            dialog.UpdateLayout();

            var message = dialog.GetVisualDescendants().OfType<TextBlock>()
                .Single(t => t.Text?.Contains("Front", StringComparison.Ordinal) == true);
            Assert.Contains("Front", message.Text, StringComparison.Ordinal);
            Assert.Contains("leave the active Design Area list", message.Text, StringComparison.Ordinal);

            var cancelButton = dialog.FindControl<Button>("CancelButton")!;
            var confirmButton = dialog.GetVisualDescendants().OfType<Button>()
                .Single(b => (b.Content as string) == "Archive design area");
            Assert.Equal("Cancel archive", AutomationProperties.GetName(cancelButton));
            Assert.Equal("Confirm archive design area", AutomationProperties.GetName(confirmButton));
            Assert.True(cancelButton.IsFocused);

            HeadlessWindowExtensions.KeyPress(dialog, Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, string.Empty);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.False(dialog.IsVisible);
        }
        finally
        {
            if (dialog.IsVisible) dialog.Close();
        }
    }

    private static CatalogSetupViewModel CreateStandaloneCatalogWithPendingDesignAreaArchive()
    {
        var store = new Store(Guid.NewGuid(), "North Star", null, false, Now, Now, "{}");
        var repository = new InMemoryWorkspaceRepository(Snapshot(store, true, true, true));
        var catalog = new CatalogSetupViewModel(
            new CatalogSetupService(repository),
            new MockupTemplateSetupService(repository));
        catalog.LoadForStoreAsync(store.Id, default).GetAwaiter().GetResult();
        var offering = Assert.Single(catalog.Offerings);
        catalog.SelectOffering(offering.Id);
        catalog.ArchivePlaceholderCommand.Execute(Assert.Single(catalog.DesignAreaCards));
        return catalog;
    }

    private static StoreEditorWindow CreateEditorWindow(
        bool includeNormalizedCatalog = true,
        bool useFixedProviderOffering = false,
        bool includeOfferingOptions = false,
        IProviderCatalogCandidateSource? providerCatalog = null,
        bool showWindow = true,
        Store? customStore = null,
        bool primaryArtworkDesignArea = false,
        Niche? customNiche = null,
        IMockupTemplateSourceImageService? sourceImages = null,
        INichePopulationService? nichePopulationService = null,
        IAssetFilePicker? filePicker = null,
        IRasterImageMetadataReader? rasterImageMetadataReader = null,
        IMockupSourceMetadataAssistanceService? mockupSourceMetadataAssistance = null,
        bool includeOfferingDependents = true,
        bool includeDesignArea = true,
        bool includeArchivedOffering = false,
        bool includeBlueprintOffering = true)
    {
        var store = customStore ?? new Store(Guid.NewGuid(), "North Star", null, false, Now, Now, "{}");
        var repository = new InMemoryWorkspaceRepository(Snapshot(store, includeNormalizedCatalog, useFixedProviderOffering, includeOfferingOptions, primaryArtworkDesignArea, customNiche, includeOfferingDependents, includeDesignArea, includeArchivedOffering, includeBlueprintOffering));
        var viewModel = new StoreManagementViewModel(
            new StoreManagementService(repository, new FusionCanvas.Integration.Stores.StoreContextMapper()),
            new NicheManagementService(repository),
            new TagManagementService(repository),
            new LegacyCatalogCompatibilityService(repository),
            new CatalogSetupService(repository),
            new MockupTemplateSetupService(repository),
            new OfferingManagementService(repository, providerCatalog),
            providerCatalog,
            sourceImages: sourceImages,
            filePicker: filePicker,
            workspaceRepository: repository,
            nichePopulationService: nichePopulationService,
            rasterImageMetadataReader: rasterImageMetadataReader,
            mockupSourceMetadataAssistance: mockupSourceMetadataAssistance,
            mockupPlacementPreviewReader: new LocalMockupPlacementPreviewReader());
        viewModel.LoadAsync(default).GetAwaiter().GetResult();
        var window = new StoreEditorWindow { DataContext = viewModel };
        if (showWindow)
        {
            window.Show();
            window.UpdateLayout();
            window.UpdateLayout();
        }
        return window;
    }

    private static int SubscriptionCount(object source, string eventName)
    {
        var eventField = source.GetType().GetField(
            eventName,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        return (eventField?.GetValue(source) as Delegate)?.GetInvocationList().Length ?? 0;
    }

    private sealed class RecordingGeometryStore : IWindowGeometryStore
    {
        public Dictionary<string, WindowGeometrySettings> WindowGeometry { get; } = new();

        IReadOnlyDictionary<string, WindowGeometrySettings> IWindowGeometryStore.WindowGeometry => WindowGeometry;

        public void UpdateWindowGeometry(string windowKey, WindowGeometrySettings? geometry)
        {
            if (geometry is null) WindowGeometry.Remove(windowKey);
            else WindowGeometry[windowKey] = geometry;
        }
    }

    private static StoreEditorWindow CreateEditorWindowAfterWorkspaceSwitch()
    {
        // The second workspace's catalog is normalized-only: the Blueprint Offering
        // has no legacy FulfillmentOffering mirror until catalog synchronization repairs it.
        var workspaceA = WorkspaceSnapshot.DefaultWorkspace(Now);
        var workspaceB = new FusionCanvas.Domain.Workspace.Workspace(Guid.NewGuid(), "Seasonal", null, false, Now, Now, "{}");
        var storeA = new Store(Guid.NewGuid(), workspaceA.Id, "Alpha Tees", null, false, Now, Now, "{}");
        var storeB = new Store(Guid.NewGuid(), workspaceB.Id, "SwiftPod Store", null, false, Now, Now, "{}");
        var product = new StoreProduct(Guid.NewGuid(), storeB.Id, "Gildan 64000 t-shirt", null, null, Now, Now, "{}");
        var blueprint = new Blueprint(product.Id, storeB.Id, product.Name, product.Description, false, Now, Now);
        var provider = new PrintProvider(Guid.NewGuid(), storeB.Id, "SwiftPOD", null, false, Now, Now);
        var normalizedOffering = new BlueprintOffering(
            Guid.NewGuid(), blueprint.Id, storeB.Id, "Gildan 64000", null,
            BlueprintOfferingKind.FixedPrintProvider, provider.Id, null, null, null, false, Now, Now);
        var snapshot = new WorkspaceSnapshot(
            [workspaceA, workspaceB],
            [storeA, storeB],
            [], [], [], [], [], [], [], [])
        {
            StoreProducts = [product],
            Blueprints = [blueprint],
            PrintProviders = [provider],
            BlueprintOfferings = [normalizedOffering]
        };
        var repository = new InMemoryWorkspaceRepository(snapshot);
        var viewModel = new StoreManagementViewModel(
            new StoreManagementService(repository, new FusionCanvas.Integration.Stores.StoreContextMapper()),
            new NicheManagementService(repository),
            new TagManagementService(repository),
            new LegacyCatalogCompatibilityService(repository),
            new CatalogSetupService(repository),
            new MockupTemplateSetupService(repository),
            new OfferingManagementService(repository));
        viewModel.LoadAsync(default).GetAwaiter().GetResult();
        viewModel.SetActiveWorkspaceAsync(workspaceB.Id).GetAwaiter().GetResult();
        var window = new StoreEditorWindow { DataContext = viewModel };
        window.Show();
        window.UpdateLayout();
        window.UpdateLayout();
        return window;
    }

    private static Button? FindButton(Window window, string content) =>
        window.GetVisualDescendants()
            .OfType<Button>()
            .FirstOrDefault(b => IsEffectivelyVisible(b) &&
                (string.Equals(b.Content as string, content, System.StringComparison.Ordinal) ||
                 b.GetVisualDescendants().OfType<TextBlock>().Any(text =>
                     string.Equals(text.Text, content, System.StringComparison.Ordinal))));

    private static void ClickControl(Window window, Control control)
    {
        var position = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window);
        Assert.NotNull(position);
        HeadlessWindowExtensions.MouseDown(window, position!.Value, MouseButton.Left, RawInputModifiers.None);
        HeadlessWindowExtensions.MouseUp(window, position.Value, MouseButton.Left, RawInputModifiers.None);
    }

    private static bool IsEffectivelyVisible(Control control)
    {
        for (Control? current = control; current is not null; current = current.Parent as Control)
        {
            if (!current.IsVisible)
            {
                return false;
            }
        }

        return true;
    }

    private static async Task WaitForAsync(Func<bool> predicate)
    {
        for (var attempt = 0; attempt < 100 && !predicate(); attempt++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }
        Assert.True(predicate());
    }

    private sealed class BlockingMockupMetadataAssistanceService : IMockupSourceMetadataAssistanceService
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<AiAvailabilityResult> GetAvailabilityAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new AiAvailabilityResult(AiAvailabilityKind.Ready, "ready", false));

        public async Task<MockupSourceMetadataAssistanceResult> AssistAsync(
            MockupSourceMetadataAssistanceRequest request,
            CancellationToken cancellationToken = default)
        {
            Started.TrySetResult();
            await Completion.Task.WaitAsync(cancellationToken);
            return new(true, "done", []);
        }
    }

    private sealed class HeadlessSourceImageService(MockupTemplateSourceState? state = null) : IMockupTemplateSourceImageService
    {
        public MockupTemplateCoveragePlan? PlannedCoverage { get; set; }

        public Task<MockupTemplateSourceState> LoadAsync(Guid storeId, Guid templateId, CancellationToken cancellationToken = default) =>
            Task.FromResult(state ?? new MockupTemplateSourceState([], [], false));

        public Task<MockupTemplateCoveragePlan?> PlanAsync(Guid storeId, Guid templateId, MockupTemplateCoverageGroupingStrategy groupingStrategy = MockupTemplateCoverageGroupingStrategy.ColorFirst, CancellationToken cancellationToken = default) =>
            Task.FromResult(PlannedCoverage ?? state?.CoveragePlan);

        public Task<MockupTemplateSetupResult> AddAsync(AddLocalMockupTemplateSourceRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<MockupTemplateSetupResult> UpdateAsync(UpdateLocalMockupTemplateSourceRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class DeterministicMockupSourceFilePicker(IReadOnlyList<string> paths) : IAssetFilePicker
    {
        public Task<string?> PickImportFileAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<string?>(paths.FirstOrDefault());

        public Task<IReadOnlyList<string>> PickImportFilesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(paths);
    }

    private sealed class FixedMockupRasterImageMetadataReader : IRasterImageMetadataReader
    {
        public Task<RasterImageInfo> ReadAsync(string sourcePath, CancellationToken cancellationToken = default) =>
            Task.FromResult(new RasterImageInfo(1600, 1200));
    }

    private sealed class HeadlessCredentialStore : IStorePrintifyCredentialStore
    {
        public Task<PrintifyCredentialReadResult> ReadAsync(StoreCredentialScope scope, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PrintifyCredentialReadResult(new(PrintifyConfigurationKind.Available, "available"), "test-key"));

        public Task<PrintifyConfigurationResult> SaveAsync(StoreCredentialScope scope, string key, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class HeadlessCredentialVerifier : IPrintifyCredentialVerifier
    {
        public Task<PrintifyConfigurationResult> VerifyAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PrintifyConfigurationResult(PrintifyConfigurationKind.Verified, "verified"));
    }

    private sealed class HeadlessCatalogClient : IPrintifyCatalogClient
    {
        public int SelectedCalls { get; private set; }
        public IReadOnlyList<PrintifyShopProductSummary> ShopProducts { get; init; } = [new("product-a", "Loading Spinner T-shirt | Minimal Tech Graphic", null, 68, 9, "Gildan 64000")];
        public IReadOnlyList<PrintifyShopBlueprintSummary> ShopBlueprints { get; init; } = [new(68, "Gildan 64000", 1, [new(9, "SwiftPOD")], ["Loading Spinner T-shirt | Minimal Tech Graphic"])];
        public List<string> SelectedProductIds { get; } = [];
        public List<int> SelectedBlueprintIds { get; } = [];

        public Task<PrintifyCatalogResult> LoadShopBlueprintsAsync(string key, int shopId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PrintifyCatalogResult(PrintifyCatalogResultKind.Succeeded, "loaded", ShopBlueprints: ShopBlueprints));

        public Task<PrintifyCatalogResult> LoadSelectedBlueprintsAsync(string key, int shopId, IReadOnlyCollection<int> blueprintIds, CancellationToken cancellationToken = default)
        {
            SelectedBlueprintIds.AddRange(blueprintIds);
            return LoadSelectedAsync(key, blueprintIds, cancellationToken);
        }

        public Task<PrintifyCatalogResult> LoadShopProductsAsync(string key, int shopId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PrintifyCatalogResult(PrintifyCatalogResultKind.Succeeded, "loaded", Products: ShopProducts));

        public async Task<PrintifyCatalogResult> LoadSelectedProductsAsync(string key, int shopId, IReadOnlyCollection<string> productIds, CancellationToken cancellationToken = default)
        {
            SelectedProductIds.AddRange(productIds);
            var result = await LoadSelectedAsync(key, productIds.Select(id => int.TryParse(id, out var value) ? value : -1).ToArray(), cancellationToken);
            return result with { SelectedProducts = result.SelectedCatalog };
        }

        public Task<PrintifyCatalogResult> LoadBlueprintsAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PrintifyCatalogResult(PrintifyCatalogResultKind.Succeeded, "loaded", [new(68, "Tee", null, "Gildan", "5000")]));

        public Task<PrintifyCatalogResult> LoadSelectedAsync(string key, IReadOnlyCollection<int> blueprintIds, CancellationToken cancellationToken = default)
        {
            SelectedCalls++;
            return Task.FromResult(new PrintifyCatalogResult(PrintifyCatalogResultKind.Succeeded, "imported", SelectedCatalog:
            [new(new(68, "Tee", null, "Gildan", "5000"), [new(9, "SwiftPOD", [], [])])]));
        }
    }

    private static Control AssertEffectivelyVisible(Window window, string automationId)
    {
        var control = window.GetVisualDescendants().OfType<Control>()
            .Single(value => AutomationProperties.GetAutomationId(value) == automationId);
        Assert.True(IsEffectivelyVisible(control), $"{automationId} should be visible.");
        return control;
    }

    private static WorkspaceSnapshot Snapshot(
        Store store,
        bool includeNormalizedCatalog,
        bool useFixedProviderOffering,
        bool includeOfferingOptions,
        bool primaryArtworkDesignArea = false,
        Niche? customNiche = null,
        bool includeOfferingDependents = true,
        bool includeDesignArea = true,
        bool includeArchivedOffering = false,
        bool includeBlueprintOffering = true)
    {
        var product = new StoreProduct(Guid.NewGuid(), store.Id, "Gildan 64000", null, null, Now, Now, "{}");
        var offering = new FulfillmentOffering(Guid.NewGuid(), product.Id, "Printful", null, FulfillmentKind.FixedProvider, "Printful", null, Now, Now, "{}");
        var item = new Item(Guid.NewGuid(), store.Id, null, null, "Tee", null, ItemStatus.Draft, WorkflowStage.Design, false, Now, Now, "{}");
        var snapshot = new WorkspaceSnapshot(
            [WorkspaceSnapshot.DefaultWorkspace(Now)],
            [store],
            customNiche is null ? [] : [customNiche],
            [],
            [item],
            [],
            [],
            [],
            [],
            [])
        {
            StoreProducts = [product],
            FulfillmentOfferings = includeBlueprintOffering ? [offering] : []
        };

        if (!includeNormalizedCatalog)
        {
            return snapshot;
        }

        var blueprint = new Blueprint(product.Id, store.Id, product.Name, product.Description, false, Now, Now);
        var provider = new PrintProvider(Guid.NewGuid(), store.Id, "Printful", null, false, Now, Now);
        var normalizedOffering = new BlueprintOffering(
            offering.Id, blueprint.Id, store.Id, offering.Name, offering.Description,
            useFixedProviderOffering ? BlueprintOfferingKind.FixedPrintProvider : BlueprintOfferingKind.ProviderNetwork,
            useFixedProviderOffering ? provider.Id : null,
            useFixedProviderOffering ? null : "printful",
            null, offering.ExternalOfferingId, false, Now, Now);
        var colorOption = new OfferingOption(Guid.NewGuid(), offering.Id, OptionKind.Color, "Color", 0);
        var sizeOption = new OfferingOption(Guid.NewGuid(), offering.Id, OptionKind.Size, "Size", 1);
        var black = new OfferingOptionValue(Guid.NewGuid(), colorOption.Id, offering.Id, "Black", 0);
        var small = new OfferingOptionValue(Guid.NewGuid(), sizeOption.Id, offering.Id, "S", 0);
        var medium = new OfferingOptionValue(Guid.NewGuid(), sizeOption.Id, offering.Id, "M", 1);
        var variant = new OfferingVariant(Guid.NewGuid(), offering.Id, "Black / S", [black.Id, small.Id], false, Now, Now);
        var area = new OfferingPlaceholder(Guid.NewGuid(), offering.Id, "Front", null, "front", "DTG", 4500, 5400, [variant.Id], false, Now, Now);
        if (primaryArtworkDesignArea)
        {
            normalizedOffering = normalizedOffering with { PrimaryArtworkDesignAreaId = area.Id };
        }
        var template = new MockupTemplate(Guid.NewGuid(), offering.Id, area.Id, "Front black", null, 1, false, Now, Now);
        var revision = new MockupTemplateRevision(Guid.NewGuid(), template.Id, 1, area.Id, Now, providerMockupReference: "front-black", imageMapping: new MockupImageSpaceMapping(1200, 1200, 250, 200, 600, 700));
        var templateColor = new MockupTemplateColorVariant(Guid.NewGuid(), template.Id, black.Id, false, Now, Now);
        return snapshot with
        {
            Blueprints = [blueprint],
            BlueprintOfferings = includeArchivedOffering
                ? [normalizedOffering, normalizedOffering with { Id = Guid.NewGuid(), Name = "Archived Offering", IsArchived = true }]
                : includeBlueprintOffering ? [normalizedOffering] : [],
            PrintProviders = useFixedProviderOffering ? [provider] : [],
            OfferingOptions = includeOfferingOptions ? [colorOption, sizeOption] : [],
            OfferingOptionValues = includeOfferingOptions ? [black, small, medium] : [],
            OfferingVariants = includeOfferingOptions ? [variant] : [],
            OfferingPlaceholders = includeOfferingOptions && includeOfferingDependents && includeDesignArea ? [area] : [],
            MockupTemplates = includeOfferingOptions && includeOfferingDependents && includeDesignArea ? [template] : [],
            MockupTemplateColorVariants = includeOfferingOptions && includeOfferingDependents && includeDesignArea ? [templateColor] : [],
            MockupTemplateRevisions = includeOfferingOptions && includeOfferingDependents && includeDesignArea ? [revision] : []
        };
    }

    private sealed class InMemoryWorkspaceRepository(WorkspaceSnapshot? snapshot = null) : IWorkspaceRepository
    {
        private WorkspaceSnapshot _snapshot = snapshot ?? WorkspaceSnapshot.Empty;

        public Task SaveAsync(WorkspaceSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            _snapshot = snapshot;
            return Task.CompletedTask;
        }

        public Task<WorkspaceSnapshot> LoadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(_snapshot);
    }

    private sealed class GatedFailingWorkspaceRepository(WorkspaceSnapshot snapshot) : IWorkspaceRepository
    {
        private WorkspaceSnapshot _snapshot = snapshot;
        private bool _failNextLoad;
        private readonly TaskCompletionSource<bool> _loadStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> _releaseLoad = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task LoadStarted => _loadStarted.Task;

        public void FailNextLoadAfterGate() => _failNextLoad = true;

        public void ReleaseBlockedLoad() => _releaseLoad.TrySetResult(true);

        public Task SaveAsync(WorkspaceSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            _snapshot = snapshot;
            return Task.CompletedTask;
        }

        public async Task<WorkspaceSnapshot> LoadAsync(CancellationToken cancellationToken = default)
        {
            if (!_failNextLoad)
            {
                return _snapshot;
            }

            _failNextLoad = false;
            _loadStarted.TrySetResult(true);
            await _releaseLoad.Task.WaitAsync(cancellationToken);
            throw new IOException("Injected tag impact-count read failure.");
        }
    }

    private sealed class HeadlessNichePopulationService : INichePopulationService
    {
        public NichePopulationResult Result { get; set; } = NichePopulationResult.Success(new Dictionary<NichePopulationField, string>());

        public Task<AiAvailabilityResult> GetAvailabilityAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(AiAvailabilityResult.Ready);

        public Task<NichePopulationResult> PopulateAsync(NichePopulationRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result);
    }
}
