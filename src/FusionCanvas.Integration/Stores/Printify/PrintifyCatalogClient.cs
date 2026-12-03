using System.Text.Json;
using FusionCanvas.Application.Stores.Printify;
using FusionCanvas.Application.Telemetry;

namespace FusionCanvas.Integration.Stores.Printify;

public sealed class PrintifyCatalogClient : IPrintifyCatalogClient
{
    private readonly HttpClient _client;
    private readonly PrintifyHttpTransport _transport;
    private sealed record ProductPage(IReadOnlyList<PrintifyShopProductSummary> Products, IReadOnlyList<PrintifyCatalogBlueprint> Details, int LastPage, int? Total);
    public static Uri CatalogBaseUri { get; } = new("https://api.printify.com/v1/catalog/");
    public static Uri ApiBaseUri { get; } = new("https://api.printify.com/v1/");
    private const int MaximumResponseBytes = 8 * 1024 * 1024;

    public PrintifyCatalogClient(HttpClient client, ITelemetryRecorder? telemetry = null)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _transport = new PrintifyHttpTransport(client, telemetry: telemetry);
    }

    public static HttpClient CreateHttpClient() => new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        BaseAddress = CatalogBaseUri,
        Timeout = Timeout.InfiniteTimeSpan
    };

    public async Task<PrintifyCatalogResult> LoadShopProductsAsync(string key, int shopId, CancellationToken cancellationToken = default, IProgress<PrintifyCatalogImportProgress>? progress = null)
    {
        if (!PrintifyToken.IsValid(key)) return new(PrintifyCatalogResultKind.InvalidKey, "Enter a valid Printify key before loading shop products.");
        if (shopId <= 0) return new(PrintifyCatalogResultKind.InvalidRequest, "Select a valid Printify shop before loading products.");

        var products = new List<PrintifyShopProductSummary>();
        for (var page = 1; ; page++)
        {
            var response = await SendJsonAsync($"{ApiBaseUri}shops/{shopId}/products.json?limit=50&page={page}", key, cancellationToken).ConfigureAwait(false);
            if (response.Error is not null) return response.Error;
            using var document = response.Json!;
            try
            {
                var pageResult = ParseProductPage(document, includeDetails: false);
                products.AddRange(pageResult.Products);
                progress?.Report(new("Scanning shop products", products.Count, pageResult.Total));
                if (pageResult.LastPage <= page) break;
            }
            catch (JsonException) { return Unexpected(); }
            catch (InvalidOperationException) { return Unexpected(); }
        }

        await EnrichBlueprintNamesAsync(products, key, cancellationToken).ConfigureAwait(false);

        return products.Count == 0
            ? new(PrintifyCatalogResultKind.Empty, "The selected Printify shop has no products to import.", Products: products)
            : new(PrintifyCatalogResultKind.Succeeded, "Printify shop products loaded.", Products: products);
    }

    public async Task<PrintifyCatalogResult> LoadShopBlueprintsAsync(string key, int shopId, CancellationToken cancellationToken = default, IProgress<PrintifyCatalogImportProgress>? progress = null)
    {
        if (!PrintifyToken.IsValid(key)) return new(PrintifyCatalogResultKind.InvalidKey, "Enter a valid Printify key before loading shop products.");
        if (shopId <= 0) return new(PrintifyCatalogResultKind.InvalidRequest, "Select a valid Printify shop before loading products.");

        var products = await LoadShopProductSummariesAsync(key, shopId, cancellationToken, progress).ConfigureAwait(false);
        if (!products.Succeeded) return products;
        var summaries = products.Products!.ToList();
        await EnrichBlueprintNamesAsync(summaries, key, cancellationToken).ConfigureAwait(false);

        var groups = summaries.GroupBy(product => product.BlueprintId).ToArray();
        var blueprints = new List<PrintifyShopBlueprintSummary>(groups.Length);
        var completedBlueprints = 0;
        foreach (var group in groups)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var providers = await LoadShopProviderSummariesAsync(key, group.Key, group.Select(product => product.ProviderId).Distinct().ToArray(), cancellationToken).ConfigureAwait(false);
            if (providers is null) return Unexpected();
            var name = group.Select(product => product.BlueprintName).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? $"Blueprint {group.Key}";
            blueprints.Add(new(group.Key, name, group.Count(), providers,
                group.Select(product => product.Title).Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.Ordinal).ToArray()));
            progress?.Report(new("Resolving shop Blueprints", ++completedBlueprints, groups.Length));
        }

        var ordered = blueprints.OrderBy(value => value.BlueprintName, StringComparer.OrdinalIgnoreCase).ThenBy(value => value.BlueprintId).ToArray();
        return ordered.Length == 0
            ? new(PrintifyCatalogResultKind.Empty, "The selected Printify shop has no products from which to discover Blueprints.", Products: summaries, ShopBlueprints: ordered)
            : new(PrintifyCatalogResultKind.Succeeded, "Printify shop Blueprints loaded.", Products: summaries, ShopBlueprints: ordered);
    }

    private async Task<IReadOnlyList<PrintifyShopProviderSummary>?> LoadShopProviderSummariesAsync(
        string key,
        int blueprintId,
        IReadOnlyCollection<int> usedProviderIds,
        CancellationToken cancellationToken)
    {
        var response = await SendJsonAsync($"{CatalogBaseUri}blueprints/{blueprintId}/print_providers.json", key, cancellationToken).ConfigureAwait(false);
        if (response.Error is not null) return null;
        using var document = response.Json!;
        try
        {
            var byId = ParseProviders(document).ToDictionary(provider => provider.Id);
            if (usedProviderIds.Any(id => !byId.ContainsKey(id))) return null;
            return usedProviderIds.Distinct().Order()
                .Select(id => new PrintifyShopProviderSummary(id, byId[id].Title))
                .ToArray();
        }
        catch (JsonException) { return null; }
        catch (InvalidOperationException) { return null; }
        catch (ArgumentException) { return null; }
    }

    public async Task<PrintifyCatalogResult> LoadSelectedBlueprintsAsync(string key, int shopId, IReadOnlyCollection<int> blueprintIds, CancellationToken cancellationToken = default, IProgress<PrintifyCatalogImportProgress>? progress = null)
    {
        try
        {
            return await LoadSelectedBlueprintsCoreAsync(key, shopId, blueprintIds, cancellationToken, progress).ConfigureAwait(false);
        }
        catch (JsonException) { return Unexpected(); }
        catch (InvalidOperationException) { return Unexpected(); }
        catch (ArgumentException) { return Unexpected(); }
    }

    private async Task<PrintifyCatalogResult> LoadSelectedBlueprintsCoreAsync(string key, int shopId, IReadOnlyCollection<int> blueprintIds, CancellationToken cancellationToken, IProgress<PrintifyCatalogImportProgress>? progress)
    {
        if (!PrintifyToken.IsValid(key)) return new(PrintifyCatalogResultKind.InvalidKey, "Enter a valid Printify key before loading shop Blueprints.");
        if (shopId <= 0) return new(PrintifyCatalogResultKind.InvalidRequest, "Select a valid Printify shop before loading Blueprints.");
        if (blueprintIds is null || blueprintIds.Count == 0 || blueprintIds.Any(id => id <= 0))
            return new(PrintifyCatalogResultKind.InvalidRequest, "Select at least one valid Blueprint.");

        var shop = await LoadShopProductSummariesAsync(key, shopId, cancellationToken, progress).ConfigureAwait(false);
        if (!shop.Succeeded) return shop;
        var selectedIds = blueprintIds.Distinct().ToHashSet();
        var selectedGroups = shop.Products!.Where(product => selectedIds.Contains(product.BlueprintId)).GroupBy(product => product.BlueprintId).ToArray();
        if (selectedGroups.Length != selectedIds.Count)
            return new(PrintifyCatalogResultKind.InvalidRequest, "One or more selected Blueprints is no longer used by the selected Printify shop.");

        var selectedCatalog = new List<PrintifyCatalogBlueprint>(selectedGroups.Length);
        var providerTotal = selectedGroups.Sum(group => group.Select(product => product.ProviderId).Distinct().Count());
        var providersCompleted = 0;
        foreach (var group in selectedGroups.OrderBy(value => value.Key))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var blueprintResult = await LoadCatalogBlueprintSummaryAsync(key, group.Key, cancellationToken).ConfigureAwait(false);
            if (!blueprintResult.Succeeded) return blueprintResult;
            var blueprintSummary = blueprintResult.Blueprints!.Single();
            var providers = new List<PrintifyCatalogProvider>();
            foreach (var providerGroup in group.GroupBy(product => product.ProviderId).OrderBy(value => value.Key))
            {
                var options = MergeOptionDefinitions(providerGroup.SelectMany(product => product.Options).ToArray());
                var catalogProviderResult = await LoadCatalogProviderAsync(key, group.Key, providerGroup.Key, options, cancellationToken).ConfigureAwait(false);
                if (!catalogProviderResult.Succeeded) return catalogProviderResult;
                var catalogProvider = catalogProviderResult.SelectedCatalog!.Single().Providers.Single();

                var optionValueIds = options.SelectMany(option => option.Values).Select(value => value.Id).ToHashSet();
                var sellableVariants = catalogProvider.Variants.Where(variant => variant.IsEnabled).ToArray();
                if (sellableVariants.Any(variant => variant.OptionValueIds.Count == 0 || variant.OptionValueIds.Any(id => !optionValueIds.Contains(id))))
                    return new(PrintifyCatalogResultKind.UnexpectedResponse, "Printify catalog option data does not cover every sellable Variant.");
                providers.Add(catalogProvider with { Options = options, Variants = sellableVariants });
                progress?.Report(new("Loading Provider catalogs", ++providersCompleted, providerTotal));
            }

            selectedCatalog.Add(new(blueprintSummary, providers));
        }

        return new(PrintifyCatalogResultKind.Succeeded, "Selected Printify Blueprints loaded.", SelectedCatalog: selectedCatalog, SelectedProducts: selectedCatalog);
    }

    private static IReadOnlyList<PrintifyCatalogOption> MergeOptionDefinitions(IEnumerable<PrintifyCatalogOption> source)
    {
        var merged = new Dictionary<(string Name, string Type), Dictionary<int, PrintifyCatalogOptionValue>>();
        var display = new Dictionary<(string Name, string Type), (string Name, string Type)>();
        foreach (var option in source)
        {
            var key = (option.Name.Trim().ToUpperInvariant(), option.Type.Trim().ToUpperInvariant());
            if (!merged.TryGetValue(key, out var values))
            {
                values = [];
                merged.Add(key, values);
                display.Add(key, (option.Name.Trim(), option.Type.Trim()));
            }

            foreach (var value in option.Values)
            {
                if (values.TryGetValue(value.Id, out var existing) && !string.Equals(existing.Title, value.Title.Trim(), StringComparison.Ordinal))
                    throw new JsonException();
                values[value.Id] = new PrintifyCatalogOptionValue(value.Id, value.Title.Trim(), existing?.Hex ?? value.Hex);
            }
        }

        return merged.Select(pair => new PrintifyCatalogOption(display[pair.Key].Name, display[pair.Key].Type,
                pair.Value.OrderBy(value => value.Key).Select(value => value.Value).ToArray()))
            .OrderBy(option => option.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public async Task<PrintifyCatalogResult> LoadSelectedProductsAsync(string key, int shopId, IReadOnlyCollection<string> productIds, CancellationToken cancellationToken = default)
    {
        try
        {
            return await LoadSelectedProductsCoreAsync(key, shopId, productIds, cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException) { return Unexpected(); }
        catch (InvalidOperationException) { return Unexpected(); }
        catch (ArgumentException) { return Unexpected(); }
    }

    private async Task<PrintifyCatalogResult> LoadSelectedProductsCoreAsync(string key, int shopId, IReadOnlyCollection<string> productIds, CancellationToken cancellationToken = default)
    {
        if (productIds is null || productIds.Count == 0 || productIds.Any(string.IsNullOrWhiteSpace))
            return new(PrintifyCatalogResultKind.InvalidRequest, "Select at least one valid Printify product.");
        var loaded = await LoadShopProductSummariesAsync(key, shopId, cancellationToken).ConfigureAwait(false);
        if (!loaded.Succeeded) return loaded;
        var selectedIds = productIds.Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        var selectedProducts = loaded.Products!.Where(product => selectedIds.Contains(product.ProductId)).ToList();
        if (selectedProducts.Count != selectedIds.Count)
            return new(PrintifyCatalogResultKind.InvalidRequest, "One or more selected Printify products is no longer available.");
        var catalogSummaries = new Dictionary<int, PrintifyCatalogBlueprintSummary>();
        foreach (var blueprintId in selectedProducts.Select(product => product.BlueprintId).Distinct())
        {
            var summary = await LoadCatalogBlueprintSummaryAsync(key, blueprintId, cancellationToken).ConfigureAwait(false);
            if (summary.Succeeded)
            {
                catalogSummaries[blueprintId] = summary.Blueprints![0];
            }
            else return summary;
        }

        var selected = new List<PrintifyCatalogBlueprint>();
        foreach (var product in selectedProducts)
        {
            var detail = await LoadShopProductDetailAsync(key, shopId, product.ProductId, cancellationToken).ConfigureAwait(false);
            if (!detail.Succeeded) return detail;
            var productDetail = detail.SelectedProducts![0];
            if (productDetail.ProductId != product.ProductId || productDetail.Summary.Id != product.BlueprintId || productDetail.Providers.Count != 1 || productDetail.Providers[0].Id != product.ProviderId)
                return Unexpected();
            var provider = productDetail.Providers.Single();
            var catalogProvider = await LoadCatalogProviderAsync(key, product.BlueprintId, provider.Id, null, cancellationToken).ConfigureAwait(false);
            if (!catalogProvider.Succeeded) return catalogProvider;
            var resolvedProvider = catalogProvider.SelectedCatalog![0].Providers.Single();
            var productVariants = new Dictionary<int, PrintifyCatalogVariant>();
            foreach (var productVariant in provider.Variants)
            {
                if (!productVariants.TryAdd(productVariant.Id, productVariant)) return Unexpected();
            }
            var resolvedVariants = new List<PrintifyCatalogVariant>();
            foreach (var catalogVariant in resolvedProvider.Variants)
            {
                if (!productVariants.TryGetValue(catalogVariant.Id, out var productVariant)) continue;
                var requestedPlaceholders = productVariant.Placeholders;
                var placeholders = requestedPlaceholders.Count == 0
                    ? []
                    : requestedPlaceholders.Select(requested => MatchPlaceholder(catalogVariant.Placeholders, requested)).ToArray();
                resolvedVariants.Add(catalogVariant with { OptionValueIds = productVariant.OptionValueIds, Title = productVariant.Title, IsEnabled = productVariant.IsEnabled, IsAvailable = productVariant.IsAvailable, Placeholders = placeholders, ProductionCost = productVariant.ProductionCost ?? catalogVariant.ProductionCost });
            }
            if (resolvedVariants.Count != productVariants.Count)
                return Unexpected();
            selected.Add(productDetail with
            {
                Summary = catalogSummaries[product.BlueprintId],
                Providers = [provider with { Title = resolvedProvider.Title, Variants = resolvedVariants }]
            });
        }
        if (selected.Count != selectedIds.Count)
            return new(PrintifyCatalogResultKind.UnexpectedResponse, "Printify returned incomplete product details.");
        return new(PrintifyCatalogResultKind.Succeeded, "Selected Printify shop products loaded.", Products: loaded.Products, SelectedProducts: selected);
    }

    private async Task<PrintifyCatalogResult> LoadShopProductSummariesAsync(string key, int shopId, CancellationToken cancellationToken, IProgress<PrintifyCatalogImportProgress>? progress = null)
    {
        if (!PrintifyToken.IsValid(key)) return new(PrintifyCatalogResultKind.InvalidKey, "Enter a valid Printify key before loading shop products.");
        if (shopId <= 0) return new(PrintifyCatalogResultKind.InvalidRequest, "Select a valid Printify shop before loading products.");
        var products = new List<PrintifyShopProductSummary>();
        for (var page = 1; ; page++)
        {
            var response = await SendJsonAsync($"{ApiBaseUri}shops/{shopId}/products.json?limit=50&page={page}", key, cancellationToken).ConfigureAwait(false);
            if (response.Error is not null) return response.Error;
            using var document = response.Json!;
            try
            {
                var pageResult = ParseProductPage(document, includeDetails: false);
                products.AddRange(pageResult.Products);
                progress?.Report(new("Scanning shop products", products.Count, pageResult.Total));
                if (pageResult.LastPage <= page) break;
            }
            catch (JsonException) { return Unexpected(); }
            catch (InvalidOperationException) { return Unexpected(); }
        }

        return products.Count == 0
            ? new(PrintifyCatalogResultKind.Empty, "The selected Printify shop has no products to import.", Products: products)
            : new(PrintifyCatalogResultKind.Succeeded, "Printify shop products loaded.", Products: products);
    }

    private async Task<PrintifyCatalogResult> LoadShopProductDetailAsync(string key, int shopId, string productId, CancellationToken cancellationToken)
    {
        var response = await SendJsonAsync($"{ApiBaseUri}shops/{shopId}/products/{Uri.EscapeDataString(productId)}.json", key, cancellationToken).ConfigureAwait(false);
        if (response.Error is not null) return response.Error;
        using var document = response.Json!;
        try
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new JsonException();
            var detail = ParseProductDetail(document.RootElement);
            return new(PrintifyCatalogResultKind.Succeeded, "Printify shop product loaded.", SelectedProducts: [detail]);
        }
        catch (JsonException) { return Unexpected(); }
        catch (InvalidOperationException) { return Unexpected(); }
    }

    private static PrintifyCatalogBlueprint ParseProductDetail(JsonElement item)
    {
        var productId = RequiredString(item, "id");
        var blueprintId = RequiredInt(item, "blueprint_id");
        var providerId = RequiredInt(item, "print_provider_id");
        var options = ParseProductOptions(item);
        var variants = ParseProductVariants(item);
        return new(new PrintifyCatalogBlueprintSummary(blueprintId, RequiredString(item, "title"), OptionalString(item, "description"), null, null),
            [new PrintifyCatalogProvider(providerId, $"Printify provider {providerId}", options, variants)]) { ProductId = productId };
    }

    private async Task<PrintifyCatalogResult> LoadCatalogProviderAsync(
        string key,
        int blueprintId,
        int providerId,
        IReadOnlyList<PrintifyCatalogOption>? optionDefinitions,
        CancellationToken cancellationToken)
    {
        var providersResponse = await SendJsonAsync($"{CatalogBaseUri}blueprints/{blueprintId}/print_providers.json", key, cancellationToken).ConfigureAwait(false);
        if (providersResponse.Error is not null) return providersResponse.Error;
        using var providersDocument = providersResponse.Json!;
        try
        {
            var provider = ParseProviders(providersDocument).SingleOrDefault(value => value.Id == providerId);
            if (provider is null) return Unexpected();
            var variantsResponse = await SendJsonAsync($"{CatalogBaseUri}blueprints/{blueprintId}/print_providers/{providerId}/variants.json?show-out-of-stock=1", key, cancellationToken).ConfigureAwait(false);
            if (variantsResponse.Error is not null) return variantsResponse.Error;
            using var variantsDocument = variantsResponse.Json!;
            return new(PrintifyCatalogResultKind.Succeeded, "Printify provider loaded.", SelectedCatalog: [new PrintifyCatalogBlueprint(
                new PrintifyCatalogBlueprintSummary(blueprintId, $"Blueprint {blueprintId}", null, null, null),
                [provider with { Variants = ParseVariants(variantsDocument, optionDefinitions) }])]);
        }
        catch (JsonException) { return Unexpected(); }
        catch (InvalidOperationException) { return Unexpected(); }
    }

    private static PrintifyCatalogPlaceholder MatchPlaceholder(IReadOnlyList<PrintifyCatalogPlaceholder> candidates, PrintifyCatalogPlaceholder requested)
    {
        var matches = candidates.Where(candidate =>
            string.Equals(candidate.Position, requested.Position, StringComparison.OrdinalIgnoreCase) &&
            (requested.DecorationMethod == "unknown" || string.Equals(candidate.DecorationMethod, requested.DecorationMethod, StringComparison.OrdinalIgnoreCase))).ToArray();
        return matches.Length == 1 ? matches[0] : throw new JsonException();
    }

    private async Task<PrintifyCatalogResult> LoadCatalogBlueprintSummaryAsync(string key, int blueprintId, CancellationToken cancellationToken)
    {
        var response = await SendJsonAsync($"blueprints/{blueprintId}.json", key, cancellationToken).ConfigureAwait(false);
        if (response.Error is not null) return response.Error;
        using var document = response.Json!;
        try
        {
            var summary = ParseBlueprintSummary(document);
            if (summary.Id != blueprintId) return Unexpected();
            return new(PrintifyCatalogResultKind.Succeeded, "Printify Blueprint loaded.", Blueprints: [summary]);
        }
        catch (JsonException) { return Unexpected(); }
        catch (InvalidOperationException) { return Unexpected(); }
    }

    private static ProductPage ParseProductPage(JsonDocument document, bool includeDetails)
    {
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
            throw new JsonException();
        var lastPage = root.TryGetProperty("last_page", out var last) && last.TryGetInt32(out var value) && value > 0 ? value : 1;
        var total = root.TryGetProperty("total", out var totalElement) && totalElement.TryGetInt32(out var totalValue) && totalValue >= 0 ? totalValue : (int?)null;
        var summaries = new List<PrintifyShopProductSummary>();
        var details = new List<PrintifyCatalogBlueprint>();
        foreach (var item in data.EnumerateArray())
        {
            var productId = RequiredString(item, "id");
            var blueprintId = RequiredInt(item, "blueprint_id");
            var providerId = RequiredInt(item, "print_provider_id");
            var title = RequiredString(item, "title");
            summaries.Add(new(productId, title, OptionalString(item, "description"), blueprintId, providerId)
            {
                Options = ParseProductOptions(item)
            });
            if (!includeDetails) continue;
            var options = ParseProductOptions(item);
            var variants = ParseProductVariants(item);
            details.Add(new(new PrintifyCatalogBlueprintSummary(blueprintId, title, OptionalString(item, "description"), null, null),
                [new PrintifyCatalogProvider(providerId, $"Printify provider {providerId}", options, variants)]) { ProductId = productId });
        }
        return new(summaries, details, lastPage, total);
    }

    private async Task EnrichBlueprintNamesAsync(List<PrintifyShopProductSummary> products, string key, CancellationToken cancellationToken)
    {
        foreach (var blueprintId in products.Select(product => product.BlueprintId).Distinct().ToArray())
        {
            var response = await SendJsonAsync($"{CatalogBaseUri}blueprints/{blueprintId}.json", key, cancellationToken).ConfigureAwait(false);
            if (response.Error is not null) continue;
            using var document = response.Json!;
            try
            {
                var name = ParseBlueprintName(document);
                if (string.IsNullOrWhiteSpace(name)) continue;
                for (var index = 0; index < products.Count; index++)
                {
                    if (products[index].BlueprintId == blueprintId)
                        products[index] = products[index] with { BlueprintName = name };
                }
            }
            catch (JsonException) { }
            catch (InvalidOperationException) { }
        }
    }

    private static string? ParseBlueprintName(JsonDocument document)
    {
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw new JsonException();
        var brand = OptionalString(root, "brand")?.Trim();
        var model = OptionalString(root, "model")?.Trim();
        var combined = string.Join(" ", new[] { brand, model }.Where(value => !string.IsNullOrWhiteSpace(value)));
        return string.IsNullOrWhiteSpace(combined) ? OptionalString(root, "title")?.Trim() : combined;
    }

    private static List<PrintifyCatalogOption> ParseProductOptions(JsonElement item)
    {
        if (!item.TryGetProperty("options", out var options) || options.ValueKind != JsonValueKind.Array) return [];
        return options.EnumerateArray().Select(option => new PrintifyCatalogOption(
            RequiredString(option, "name"), OptionalString(option, "type") ?? "other",
            option.TryGetProperty("values", out var values) && values.ValueKind == JsonValueKind.Array
                ? values.EnumerateArray().Select(value => new PrintifyCatalogOptionValue(RequiredInt(value, "id"), RequiredString(value, "title"), ReadOptionValueHex(value))).ToList()
                : throw new JsonException())).ToList();
    }

    private static string? ReadOptionValueHex(JsonElement value)
    {
        var legacyHex = OptionalString(value, "hex") ?? OptionalString(value, "hex_color");
        if (IsValidHexColor(legacyHex))
            return legacyHex;

        if (!value.TryGetProperty("colors", out var colors) || colors.ValueKind != JsonValueKind.Array)
            return null;

        return colors.EnumerateArray()
            .Where(color => color.ValueKind == JsonValueKind.String)
            .Select(color => color.GetString())
            .FirstOrDefault(IsValidHexColor);
    }

    private static bool IsValidHexColor(string? value) => value is { Length: 7 or 4 }
        && value[0] == '#'
        && value[1..].All(Uri.IsHexDigit);

    private static List<PrintifyCatalogVariant> ParseProductVariants(JsonElement item)
    {
        if (!item.TryGetProperty("variants", out var variants) || variants.ValueKind != JsonValueKind.Array) throw new JsonException();
        var areas = item.TryGetProperty("print_areas", out var printAreas) && printAreas.ValueKind == JsonValueKind.Array
            ? printAreas.EnumerateArray().ToList() : [];
        var variantIds = variants.EnumerateArray().Select(variant => RequiredInt(variant, "id")).ToHashSet();
        foreach (var area in areas)
        {
            if (!area.TryGetProperty("variant_ids", out var ids) || ids.ValueKind != JsonValueKind.Array) throw new JsonException();
            foreach (var value in ids.EnumerateArray())
            {
                if (!value.TryGetInt32(out var areaId) || areaId <= 0 || !variantIds.Contains(areaId)) throw new JsonException();
            }
        }
        return variants.EnumerateArray().Select(variant =>
        {
            var id = RequiredInt(variant, "id");
            var placeholders = new List<PrintifyCatalogPlaceholder>();
            foreach (var area in areas)
            {
                if (!area.TryGetProperty("variant_ids", out var ids) || ids.ValueKind != JsonValueKind.Array || !ids.EnumerateArray().Any(value => value.TryGetInt32(out var areaId) && areaId == id)) continue;
                if (!area.TryGetProperty("placeholders", out var areaPlaceholders) || areaPlaceholders.ValueKind != JsonValueKind.Array) throw new JsonException();
                foreach (var placeholder in areaPlaceholders.EnumerateArray())
                {
                    placeholders.Add(new(RequiredString(placeholder, "position"), OptionalString(placeholder, "decoration_method") ?? "unknown", 1, 1));
                }
            }
            return new PrintifyCatalogVariant(id, RequiredString(variant, "title"), OptionalBool(variant, "is_enabled", true), OptionalBool(variant, "is_available", true), ParseOptionIds(variant), placeholders, OptionalProductionCost(variant));
        }).ToList();
    }

    public async Task<PrintifyCatalogResult> LoadBlueprintsAsync(string key, CancellationToken cancellationToken = default, IProgress<PrintifyCatalogImportProgress>? progress = null)
    {
        if (!PrintifyToken.IsValid(key))
            return new(PrintifyCatalogResultKind.InvalidKey, "Enter a valid Printify key before loading the catalog.");

        var response = await SendJsonAsync("blueprints.json", key, cancellationToken).ConfigureAwait(false);
        if (response.Error is not null) return response.Error;
        using var document = response.Json!;
        try
        {
            var summaries = ParseBlueprintSummaries(document);
            return summaries.Count == 0
                ? new(PrintifyCatalogResultKind.Empty, "Printify returned no Blueprints.", summaries)
                : new(PrintifyCatalogResultKind.Succeeded, "Printify Blueprints loaded.", summaries);
        }
        catch (JsonException) { return Unexpected(); }
        catch (InvalidOperationException) { return Unexpected(); }
    }

    Task<PrintifyCatalogResult> IPrintifyCatalogClient.LoadBlueprintsAsync(string key, CancellationToken cancellationToken) =>
        LoadBlueprintsAsync(key, cancellationToken, null);

    public async Task<PrintifyCatalogResult> LoadSelectedAsync(
        string key,
        IReadOnlyCollection<int> blueprintIds,
        CancellationToken cancellationToken = default,
        IProgress<PrintifyCatalogImportProgress>? progress = null)
    {
        if (!PrintifyToken.IsValid(key))
            return new(PrintifyCatalogResultKind.InvalidKey, "Enter a valid Printify key before loading the catalog.");
        if (blueprintIds is null || blueprintIds.Count == 0 || blueprintIds.Any(id => id <= 0))
            return new(PrintifyCatalogResultKind.InvalidRequest, "Select at least one valid Blueprint.");

        var summariesResult = await LoadBlueprintsAsync(key, cancellationToken).ConfigureAwait(false);
        if (!summariesResult.Succeeded) return summariesResult;
        var summaries = summariesResult.Blueprints!.Where(summary => blueprintIds.Contains(summary.Id)).ToDictionary(summary => summary.Id);
        if (summaries.Count != blueprintIds.Distinct().Count())
            return new(PrintifyCatalogResultKind.InvalidRequest, "One or more selected Blueprints is no longer available.");

        var selected = new List<PrintifyCatalogBlueprint>();
        foreach (var id in blueprintIds.Distinct())
        {
            var providersResponse = await SendJsonAsync($"blueprints/{id}/print_providers.json", key, cancellationToken).ConfigureAwait(false);
            if (providersResponse.Error is not null) return providersResponse.Error;
            using var providersDocument = providersResponse.Json!;
            var providers = ParseProviders(providersDocument);
            var resolved = new List<PrintifyCatalogProvider>();
            foreach (var provider in providers)
            {
                var variantsResponse = await SendJsonAsync($"blueprints/{id}/print_providers/{provider.Id}/variants.json?show-out-of-stock=1", key, cancellationToken).ConfigureAwait(false);
                if (variantsResponse.Error is not null) return variantsResponse.Error;
                using var variantsDocument = variantsResponse.Json!;
                resolved.Add(provider with { Variants = ParseVariants(variantsDocument) });
            }
            selected.Add(new(summaries[id], resolved));
        }

        return new(PrintifyCatalogResultKind.Succeeded, "Selected Printify catalog data loaded.", summariesResult.Blueprints, selected);
    }

    Task<PrintifyCatalogResult> IPrintifyCatalogClient.LoadSelectedAsync(string key, IReadOnlyCollection<int> blueprintIds, CancellationToken cancellationToken) =>
        LoadSelectedAsync(key, blueprintIds, cancellationToken, null);

    private async Task<(JsonDocument? Json, PrintifyCatalogResult? Error)> SendJsonAsync(
        string relativePath,
        string key,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var uri = Uri.TryCreate(relativePath, UriKind.Absolute, out var absolute)
            ? absolute
            : new Uri(_client.BaseAddress ?? ApiBaseUri, relativePath);
        var response = await _transport.SendAsync(HttpMethod.Get, uri, key, maximumResponseBytes: MaximumResponseBytes, cancellationToken: cancellationToken).ConfigureAwait(false);
        if (!response.Succeeded)
        {
            return (null, response.Outcome switch
            {
                PrintifyTransportOutcome.InvalidCredential => new(PrintifyCatalogResultKind.InvalidKey, "The Printify key is invalid or expired."),
                PrintifyTransportOutcome.PermissionDenied => new(PrintifyCatalogResultKind.PermissionDenied, "The Printify key lacks catalog permission."),
                PrintifyTransportOutcome.RateLimited => new(PrintifyCatalogResultKind.RateLimited, "Printify is rate limiting requests. Try again later."),
                PrintifyTransportOutcome.NetworkFailure => new(PrintifyCatalogResultKind.NetworkFailure, "Printify is temporarily unavailable. Try again later."),
                _ => Unexpected()
            });
        }

        try
        {
            return (JsonDocument.Parse(response.Body), null);
        }
        catch (JsonException)
        {
            return (null, Unexpected());
        }
    }

    private static PrintifyCatalogResult Unexpected() => new(PrintifyCatalogResultKind.UnexpectedResponse, "Printify returned an unexpected catalog response.");

    private static List<PrintifyCatalogBlueprintSummary> ParseBlueprintSummaries(JsonDocument document)
    {
        if (document.RootElement.ValueKind != JsonValueKind.Array) throw new JsonException();
        return document.RootElement.EnumerateArray().Select(ParseBlueprintSummary).ToList();
    }

    private static PrintifyCatalogBlueprintSummary ParseBlueprintSummary(JsonElement item) => new(
        RequiredInt(item, "id"), RequiredString(item, "title"), OptionalString(item, "description"),
        OptionalString(item, "brand"), OptionalString(item, "model"));

    private static PrintifyCatalogBlueprintSummary ParseBlueprintSummary(JsonDocument document)
    {
        if (document.RootElement.ValueKind != JsonValueKind.Object) throw new JsonException();
        return ParseBlueprintSummary(document.RootElement);
    }

    private static List<PrintifyCatalogProvider> ParseProviders(JsonDocument document)
    {
        if (document.RootElement.ValueKind != JsonValueKind.Array) throw new JsonException();
        return document.RootElement.EnumerateArray().Select(item => new PrintifyCatalogProvider(
            RequiredInt(item, "id"), RequiredString(item, "title"), [], [])).ToList();
    }

    private static List<PrintifyCatalogVariant> ParseVariants(
        JsonDocument document,
        IReadOnlyList<PrintifyCatalogOption>? optionDefinitions = null)
    {
        var root = document.RootElement;
        var variants = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("variants", out var objectVariants)
            ? objectVariants
            : root;
        if (variants.ValueKind != JsonValueKind.Array) throw new JsonException();
        return variants.EnumerateArray().Select(item =>
        {
            var enabled = OptionalBool(item, "is_enabled", true);
            return new PrintifyCatalogVariant(
                RequiredInt(item, "id"), RequiredString(item, "title"),
                enabled, OptionalBool(item, "is_available", true),
                ParseCatalogVariantOptionIds(item, enabled ? optionDefinitions : null),
                ParsePlaceholders(item), OptionalProductionCost(item));
        }).ToList();
    }

    private static IReadOnlyList<int> ParseCatalogVariantOptionIds(
        JsonElement variant,
        IReadOnlyList<PrintifyCatalogOption>? optionDefinitions)
    {
        if (optionDefinitions is null || !variant.TryGetProperty("options", out var options) || options.ValueKind != JsonValueKind.Object)
            return ParseOptionIds(variant);

        // Catalog variants give choice labels. The shop's option definitions supply their stable IDs.
        var optionIds = new HashSet<int>();
        foreach (var choice in options.EnumerateObject())
        {
            var label = choice.Value.ValueKind == JsonValueKind.String ? choice.Value.GetString()?.Trim() : null;
            if (string.IsNullOrEmpty(label))
                throw new JsonException();

            var optionName = choice.Name.Trim();
            var matches = optionDefinitions
                .Where(option => string.Equals(option.Type, optionName, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(option.Name, optionName, StringComparison.OrdinalIgnoreCase))
                .SelectMany(option => option.Values)
                .Where(value => string.Equals(value.Title, label, StringComparison.OrdinalIgnoreCase))
                .Select(value => value.Id)
                .Distinct()
                .Take(2)
                .ToArray();
            if (matches.Length != 1 || !optionIds.Add(matches[0]))
                throw new JsonException();
        }

        return optionIds.Order().ToArray();
    }

    private static decimal? OptionalProductionCost(JsonElement variant)
    {
        if (!variant.TryGetProperty("cost", out var cost)) return null;
        if (!cost.TryGetInt32(out var cents) || cents < 0) throw new JsonException();
        return cents / 100m;
    }

    private static List<int> ParseOptionIds(JsonElement item)
    {
        if (!item.TryGetProperty("options", out var options)) return [];
        if (options.ValueKind == JsonValueKind.Array)
            return options.EnumerateArray().Select(value => value.TryGetInt32(out var optionId) ? optionId : throw new JsonException()).ToList();
        return [];
    }

    private static List<PrintifyCatalogPlaceholder> ParsePlaceholders(JsonElement item)
    {
        if (!item.TryGetProperty("placeholders", out var placeholders) || placeholders.ValueKind != JsonValueKind.Array) return [];
        return placeholders.EnumerateArray().Select(placeholder => new PrintifyCatalogPlaceholder(
            RequiredString(placeholder, "position"), OptionalString(placeholder, "decoration_method") ?? "unknown",
            RequiredInt(placeholder, "width"), RequiredInt(placeholder, "height"))).ToList();
    }

    private static int RequiredInt(JsonElement item, string name) => item.TryGetProperty(name, out var value) && value.TryGetInt32(out var result) && result > 0 ? result : throw new JsonException();
    private static string RequiredString(JsonElement item, string name) => item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString()) ? value.GetString()! : throw new JsonException();
    private static string? OptionalString(JsonElement item, string name) => item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    private static bool OptionalBool(JsonElement item, string name, bool fallback)
    {
        if (!item.TryGetProperty(name, out var value)) return fallback;
        return value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : fallback;
    }
}
