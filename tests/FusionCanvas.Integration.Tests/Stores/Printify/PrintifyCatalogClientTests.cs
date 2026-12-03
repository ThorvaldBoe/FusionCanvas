using System.Net;
using FusionCanvas.Application.Stores.Printify;
using FusionCanvas.Integration.Stores.Printify;

namespace FusionCanvas.Integration.Tests.Stores.Printify;

public sealed class PrintifyCatalogClientTests
{
    [Fact]
    public async Task EnrichesShopProductsWithBlueprintNameAndFallsBackWhenMetadataIsUnavailable()
    {
        var requests = new List<string>();
        using var client = new HttpClient(new Handler((request, _) =>
        {
            requests.Add(request.RequestUri!.AbsolutePath);
            if (request.RequestUri.AbsolutePath.EndsWith("/blueprints/68.json", StringComparison.Ordinal))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"id\":68,\"title\":\"T-Shirt\",\"brand\":\"Gildan\",\"model\":\"64000\"}") });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"last_page\":1,\"data\":[{\"id\":\"product-a\",\"title\":\"Loading Spinner T-shirt | Minimal Tech Graphic\",\"blueprint_id\":68,\"print_provider_id\":9,\"variants\":[{\"id\":1,\"title\":\"One size\"}]}]}")
            });
        })) { BaseAddress = PrintifyCatalogClient.ApiBaseUri };

        var result = await new PrintifyCatalogClient(client).LoadShopProductsAsync("synthetic-key", 42, TestContext.Current.CancellationToken);

        var product = Assert.Single(result.Products!);
        Assert.Equal("Gildan 64000", product.BlueprintName);
        Assert.Contains("/v1/catalog/blueprints/68.json", requests);
    }

    [Fact]
    public async Task LoadsProductsFromSelectedShopAcrossPages()
    {
        var requests = new List<string>();
        using var client = new HttpClient(new Handler((request, _) =>
        {
            requests.Add(request.RequestUri!.AbsoluteUri);
            var page = request.RequestUri.Query.Contains("page=2", StringComparison.Ordinal);
            var product = page
                ? "{\"id\":\"product-b\",\"title\":\"Gift\",\"description\":\"B\",\"blueprint_id\":68,\"print_provider_id\":9,\"options\":[],\"variants\":[{\"id\":2,\"title\":\"One size\",\"options\":[],\"is_enabled\":true,\"is_available\":true}],\"print_areas\":[{\"variant_ids\":[2],\"placeholders\":[{\"position\":\"front\",\"images\":[{\"width\":100,\"height\":100}]}]}]}"
                : "{\"id\":\"product-a\",\"title\":\"Listing\",\"description\":\"A\",\"blueprint_id\":68,\"print_provider_id\":9,\"options\":[],\"variants\":[{\"id\":1,\"title\":\"One size\",\"options\":[],\"is_enabled\":true,\"is_available\":true}],\"print_areas\":[{\"variant_ids\":[1],\"placeholders\":[{\"position\":\"front\",\"images\":[{\"width\":100,\"height\":100}]}]}]}";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($"{{\"current_page\":{(page ? 2 : 1)},\"last_page\":2,\"data\":[{product}]}}")
            });
        })) { BaseAddress = PrintifyCatalogClient.ApiBaseUri };

        var result = await new PrintifyCatalogClient(client).LoadShopProductsAsync("synthetic-key", 42, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, result.Message);
        Assert.Equal(["product-a", "product-b"], result.Products!.Select(product => product.ProductId));
        Assert.Equal("https://api.printify.com/v1/shops/42/products.json?limit=50&page=1", requests[0]);
        Assert.Equal("https://api.printify.com/v1/shops/42/products.json?limit=50&page=2", requests[1]);
    }

    [Fact]
    public async Task GroupsShopProductsByBlueprintAndLoadsFullCatalogVariantsForEveryUsedProvider()
    {
        var requests = new List<string>();
        var providerVariantQueries = new List<string>();
        using var client = new HttpClient(new Handler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            requests.Add(path);
            if (path.EndsWith("/variants.json", StringComparison.Ordinal))
                providerVariantQueries.Add(request.RequestUri.Query);
            var body = path.EndsWith("/shops/42/products.json", StringComparison.Ordinal)
                ? "{\"last_page\":1,\"total\":3,\"data\":[{\"id\":\"product-a\",\"title\":\"Listing A\",\"blueprint_id\":68,\"print_provider_id\":9,\"options\":[{\"name\":\"Color\",\"type\":\"color\",\"values\":[{\"id\":1,\"title\":\"Black\",\"colors\":[\"invalid\",\"#111111\",\"#000000\"]},{\"id\":2,\"title\":\"White\"},{\"id\":6,\"title\":\"Red\"}]},{\"name\":\"Size\",\"type\":\"size\",\"values\":[{\"id\":3,\"title\":\"S\"},{\"id\":4,\"title\":\"M\"}]}]},{\"id\":\"product-b\",\"title\":\"Listing B\",\"blueprint_id\":68,\"print_provider_id\":9,\"options\":[{\"name\":\"Color\",\"type\":\"color\",\"values\":[{\"id\":1,\"title\":\"Black\",\"hex\":\"#111111\"},{\"id\":2,\"title\":\"White\"},{\"id\":6,\"title\":\"Red\"}]},{\"name\":\"Size\",\"type\":\"size\",\"values\":[{\"id\":3,\"title\":\"S\"},{\"id\":4,\"title\":\"M\"}]}]},{\"id\":\"product-c\",\"title\":\"Listing C\",\"blueprint_id\":68,\"print_provider_id\":10,\"options\":[{\"name\":\"Color\",\"type\":\"color\",\"values\":[{\"id\":5,\"title\":\"Navy\"}]}]}]}"
                : path.EndsWith("/blueprints/68.json", StringComparison.Ordinal)
                    ? "{\"id\":68,\"title\":\"Tee\",\"brand\":\"Gildan\",\"model\":\"64000\"}"
                : path.EndsWith("/blueprints/68/print_providers.json", StringComparison.Ordinal)
                    ? "[{\"id\":9,\"title\":\"SwiftPOD\"},{\"id\":10,\"title\":\"Gooten\"},{\"id\":11,\"title\":\"Unused Provider\"}]"
                : path.EndsWith("/print_providers/9/variants.json", StringComparison.Ordinal)
                    ? "{\"variants\":[{\"id\":101,\"title\":\"Black / S\",\"options\":[1,3],\"is_enabled\":true,\"is_available\":true,\"placeholders\":[]},{\"id\":102,\"title\":\"White / M\",\"options\":[2,4],\"is_enabled\":true,\"is_available\":true,\"placeholders\":[]},{\"id\":103,\"title\":\"Red / S\",\"options\":[6,3],\"is_enabled\":true,\"is_available\":false,\"placeholders\":[]},{\"id\":104,\"title\":\"Black / XL\",\"options\":[1,7],\"is_enabled\":false,\"is_available\":true,\"placeholders\":[]}]}"
                : path.EndsWith("/print_providers/10/variants.json", StringComparison.Ordinal)
                    ? "{\"variants\":[{\"id\":201,\"title\":\"Navy\",\"options\":[5],\"is_enabled\":true,\"is_available\":true,\"placeholders\":[]},{\"id\":202,\"title\":\"Unavailable\",\"options\":[5],\"is_enabled\":true,\"is_available\":false,\"placeholders\":[]}]}"
                : path.EndsWith("/products.json", StringComparison.Ordinal)
                    ? "[]"
                    : "{}";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        })) { BaseAddress = PrintifyCatalogClient.ApiBaseUri };
        var catalog = new PrintifyCatalogClient(client);
        var progressEvents = new List<PrintifyCatalogImportProgress>();
        var progress = new InlineProgress<PrintifyCatalogImportProgress>(progressEvents.Add);

        var choices = await catalog.LoadShopBlueprintsAsync("synthetic-key", 42, TestContext.Current.CancellationToken);
        var result = await catalog.LoadSelectedBlueprintsAsync("synthetic-key", 42, [68], TestContext.Current.CancellationToken, progress);

        Assert.True(choices.Succeeded, choices.Message);
        var choice = Assert.Single(choices.ShopBlueprints!);
        Assert.Equal(68, choice.BlueprintId);
        Assert.Equal("Gildan 64000", choice.BlueprintName);
        Assert.Equal(3, choice.ShopProductCount);
        Assert.Equal([9, 10], choice.Providers.Select(provider => provider.ProviderId));
        Assert.Equal(["Gooten", "SwiftPOD"], choice.Providers.Select(provider => provider.Name).Order(StringComparer.Ordinal));
        Assert.Equal(["Listing A", "Listing B", "Listing C"], choice.ShopProductTitles.Order(StringComparer.Ordinal));

        Assert.True(result.Succeeded, result.Message);
        var blueprint = Assert.Single(result.SelectedProducts!);
        Assert.Null(blueprint.ProductId);
        Assert.Equal(68, blueprint.Summary.Id);
        Assert.Equal([9, 10], blueprint.Providers.Select(provider => provider.Id));
        var swift = blueprint.Providers.Single(provider => provider.Id == 9);
        Assert.Equal([101, 102, 103], swift.Variants.Select(variant => variant.Id));
        Assert.Equal(2, swift.Options.Count);
        Assert.Equal([1, 2, 6], swift.Options.Single(option => option.Name == "Color").Values.Select(value => value.Id));
        Assert.Equal("#111111", swift.Options.Single(option => option.Name == "Color").Values[0].Hex);
        Assert.Equal([3, 4], swift.Options.Single(option => option.Name == "Size").Values.Select(value => value.Id));
        Assert.Equal([1, 3], swift.Variants[0].OptionValueIds);
        Assert.Equal([2, 4], swift.Variants[1].OptionValueIds);
        Assert.Equal([201, 202], blueprint.Providers.Single(provider => provider.Id == 10).Variants.Select(variant => variant.Id));
        Assert.DoesNotContain(11, blueprint.Providers.Select(provider => provider.Id));
        Assert.Contains("/v1/catalog/blueprints/68/print_providers/9/variants.json", requests);
        Assert.Contains("/v1/catalog/blueprints/68/print_providers/10/variants.json", requests);
        Assert.Equal(["?show-out-of-stock=1", "?show-out-of-stock=1"], providerVariantQueries);
        Assert.DoesNotContain(requests, request => request.Contains("/products/product-", StringComparison.Ordinal));
        Assert.Equal(2, requests.Count(request => request.EndsWith("/variants.json", StringComparison.Ordinal)));
        Assert.Contains(progressEvents, value => value.Phase == "Scanning shop products" && value.Completed == 3 && value.Total == 3);
        Assert.Contains(progressEvents, value => value.Phase == "Loading Provider catalogs" && value.Completed == 2 && value.Total == 2);
    }

    private static string ProductDetail(string id, string title, int providerId, int variantId) =>
        $"{{\"id\":\"{id}\",\"title\":\"{title}\",\"blueprint_id\":68,\"print_provider_id\":{providerId},\"options\":[{{\"name\":\"Color\",\"type\":\"color\",\"values\":[{{\"id\":1,\"title\":\"Black\",\"hex\":\"#111111\"}},{{\"id\":2,\"title\":\"White\"}},{{\"id\":6,\"title\":\"Red\"}}]}},{{\"name\":\"Size\",\"type\":\"size\",\"values\":[{{\"id\":3,\"title\":\"S\"}},{{\"id\":4,\"title\":\"M\"}}]}}],\"variants\":[{{\"id\":{variantId},\"title\":\"Configured variant\",\"options\":[1,3],\"is_enabled\":true,\"is_available\":true}}],\"print_areas\":[]}}";

    [Fact]
    public async Task SelectedShopProductUsesAuthoritativeCatalogBlueprintIdentity()
    {
        using var client = new HttpClient(new Handler((request, _) =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/blueprints/68.json", StringComparison.Ordinal))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"id\":68,\"title\":\"Gildan 64000 t-shirt\",\"description\":\"Cotton\",\"brand\":\"Gildan\",\"model\":\"64000\"}")
                });
            }

            if (request.RequestUri.AbsolutePath.EndsWith("/products/product-a.json", StringComparison.Ordinal))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"id\":\"product-a\",\"title\":\"My shop title\",\"description\":\"A\",\"blueprint_id\":68,\"print_provider_id\":9,\"options\":[],\"variants\":[{\"id\":1,\"title\":\"One size\",\"options\":[],\"is_enabled\":true,\"is_available\":true}],\"print_areas\":[]}") });

            if (request.RequestUri.AbsolutePath.EndsWith("/print_providers.json", StringComparison.Ordinal))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[{\"id\":9,\"title\":\"Provider\"}]") });

            if (request.RequestUri.AbsolutePath.EndsWith("/variants.json", StringComparison.Ordinal))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"variants\":[{\"id\":1,\"title\":\"One size\",\"options\":[],\"placeholders\":[]}]}" ) });

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"last_page\":1,\"data\":[{\"id\":\"product-a\",\"title\":\"My shop title\",\"description\":\"A\",\"blueprint_id\":68,\"print_provider_id\":9,\"options\":[],\"variants\":[{\"id\":1,\"title\":\"One size\",\"options\":[],\"is_enabled\":true,\"is_available\":true}],\"print_areas\":[]}]}")
            });
        })) { BaseAddress = PrintifyCatalogClient.ApiBaseUri };

        var result = await new PrintifyCatalogClient(client).LoadSelectedProductsAsync("synthetic-key", 42, ["product-a"], TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, result.Message);
        var blueprint = Assert.Single(result.SelectedProducts!);
        Assert.Equal("Gildan 64000 t-shirt", blueprint.Summary.Title);
        Assert.Equal("Gildan", blueprint.Summary.Brand);
        Assert.Equal("64000", blueprint.Summary.Model);
    }

    [Fact]
    public async Task LoadsProductsThatHaveNoArtworkYet()
    {
        using var client = new HttpClient(new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"last_page\":1,\"data\":[{\"id\":\"product-draft\",\"title\":\"Draft product\",\"blueprint_id\":68,\"print_provider_id\":9,\"variants\":[{\"id\":33719,\"title\":\"One size\"}],\"print_areas\":[{\"variant_ids\":[33719],\"placeholders\":[{\"position\":\"front\",\"images\":[]}]}]}]}")
        }))) { BaseAddress = PrintifyCatalogClient.ApiBaseUri };

        var result = await new PrintifyCatalogClient(client).LoadShopProductsAsync("synthetic-key", 42, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, result.Message);
        Assert.Equal("product-draft", Assert.Single(result.Products!).ProductId);
    }

    [Fact]
    public async Task LoadsProviderNameFromPrintifyCatalogWhenConfirmingShopProduct()
    {
        var requests = new List<string>();
        using var client = new HttpClient(new Handler((request, _) =>
        {
            requests.Add(request.RequestUri!.AbsolutePath);
            var body = request.RequestUri.AbsolutePath.EndsWith("products.json", StringComparison.Ordinal)
                ? "{\"last_page\":1,\"data\":[{\"id\":\"product-a\",\"title\":\"Listing\",\"blueprint_id\":68,\"print_provider_id\":9,\"options\":[],\"variants\":[{\"id\":1,\"title\":\"One size\",\"options\":[]}],\"print_areas\":[]}]}"
                : request.RequestUri.AbsolutePath.EndsWith("/products/product-a.json", StringComparison.Ordinal)
                    ? "{\"id\":\"product-a\",\"title\":\"Listing\",\"blueprint_id\":68,\"print_provider_id\":9,\"options\":[],\"variants\":[{\"id\":1,\"title\":\"One size\",\"options\":[]}],\"print_areas\":[]}"
                    : request.RequestUri.AbsolutePath.EndsWith("/blueprints/68.json", StringComparison.Ordinal)
                        ? "{\"id\":68,\"title\":\"Tee\",\"brand\":\"Gildan\",\"model\":\"64000\"}"
                    : request.RequestUri.AbsolutePath.EndsWith("/variants.json", StringComparison.Ordinal)
                        ? "{\"variants\":[{\"id\":1,\"title\":\"One size\",\"options\":[],\"placeholders\":[]}]}"
                        : "[{\"id\":9,\"title\":\"SwiftPOD\"}]";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        })) { BaseAddress = PrintifyCatalogClient.ApiBaseUri };

        var result = await new PrintifyCatalogClient(client).LoadSelectedProductsAsync("synthetic-key", 42, ["product-a"], TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, result.Message);
        Assert.Equal("SwiftPOD", Assert.Single(Assert.Single(result.SelectedProducts!).Providers).Title);
        Assert.Contains("/v1/catalog/blueprints/68/print_providers.json", requests);
    }

    [Fact]
    public async Task SelectedProductPreservesCatalogCostWhenShopProductOmitsItAndDoesNotFetchUnselectedDetail()
    {
        var requests = new List<string>();
        using var client = new HttpClient(new Handler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            requests.Add(path);
            var body = path.EndsWith("products.json", StringComparison.Ordinal)
                ? "{\"last_page\":1,\"data\":[{\"id\":\"selected\",\"title\":\"Selected\",\"blueprint_id\":68,\"print_provider_id\":9},{\"id\":\"unselected\",\"title\":\"Other\",\"blueprint_id\":68,\"print_provider_id\":9}]}"
                : path.EndsWith("/products/selected.json", StringComparison.Ordinal)
                    ? "{\"id\":\"selected\",\"title\":\"Selected\",\"blueprint_id\":68,\"print_provider_id\":9,\"options\":[],\"variants\":[{\"id\":1,\"title\":\"One size\",\"options\":[]}],\"print_areas\":[{\"variant_ids\":[1],\"placeholders\":[{\"position\":\"front\",\"decoration_method\":\"dtg\",\"images\":[]}]}]}"
                    : path.EndsWith("/blueprints/68.json", StringComparison.Ordinal)
                        ? "{\"id\":68,\"title\":\"Tee\",\"brand\":\"Gildan\",\"model\":\"64000\"}"
                        : path.EndsWith("/print_providers.json", StringComparison.Ordinal)
                            ? "[{\"id\":9,\"title\":\"Provider\"}]"
                            : "{\"variants\":[{\"id\":1,\"title\":\"One size\",\"cost\":1250,\"options\":[],\"placeholders\":[{\"position\":\"front\",\"decoration_method\":\"dtg\",\"width\":4350,\"height\":5850}]}]}";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        })) { BaseAddress = PrintifyCatalogClient.ApiBaseUri };

        var result = await new PrintifyCatalogClient(client).LoadSelectedProductsAsync("synthetic-key", 42, ["selected"], TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, result.Message);
        var placeholder = Assert.Single(Assert.Single(Assert.Single(result.SelectedProducts!).Providers).Variants).Placeholders;
        var area = Assert.Single(placeholder);
        Assert.Equal(4350, area.Width);
        Assert.Equal(5850, area.Height);
        Assert.Equal(12.5m, Assert.Single(Assert.Single(result.SelectedProducts!).Providers).Variants[0].ProductionCost);
        Assert.DoesNotContain("/products/unselected.json", requests);
    }

    [Fact]
    public async Task SelectedImportFailsWhenAuthoritativeBlueprintLookupFails()
    {
        using var client = new HttpClient(new Handler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            var body = path.EndsWith("products.json", StringComparison.Ordinal)
                ? "{\"last_page\":1,\"data\":[{\"id\":\"selected\",\"title\":\"Selected\",\"blueprint_id\":68,\"print_provider_id\":9}]}"
                : "provider failure";
            var status = path.EndsWith("/blueprints/68.json", StringComparison.Ordinal) ? HttpStatusCode.BadGateway : HttpStatusCode.OK;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        })) { BaseAddress = PrintifyCatalogClient.ApiBaseUri };

        var result = await new PrintifyCatalogClient(client).LoadSelectedProductsAsync("synthetic-key", 42, ["selected"], TestContext.Current.CancellationToken);

        Assert.Equal(PrintifyCatalogResultKind.NetworkFailure, result.Kind);
    }

    [Fact]
    public async Task SelectedImportRejectsBlueprintIdentityMismatch()
    {
        using var client = new HttpClient(new Handler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            var body = path.EndsWith("products.json", StringComparison.Ordinal)
                ? "{\"last_page\":1,\"data\":[{\"id\":\"selected\",\"title\":\"Selected\",\"blueprint_id\":68,\"print_provider_id\":9}]}"
                : "{\"id\":99,\"title\":\"Wrong\"}";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        })) { BaseAddress = PrintifyCatalogClient.ApiBaseUri };

        var result = await new PrintifyCatalogClient(client).LoadSelectedProductsAsync("synthetic-key", 42, ["selected"], TestContext.Current.CancellationToken);

        Assert.Equal(PrintifyCatalogResultKind.UnexpectedResponse, result.Kind);
    }

    [Fact]
    public async Task SelectedImportRejectsUnknownPrintAreaVariant()
    {
        using var client = new HttpClient(new Handler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            var body = path.EndsWith("products.json", StringComparison.Ordinal)
                ? "{\"last_page\":1,\"data\":[{\"id\":\"selected\",\"title\":\"Selected\",\"blueprint_id\":68,\"print_provider_id\":9}]}"
                : path.EndsWith("/products/selected.json", StringComparison.Ordinal)
                    ? "{\"id\":\"selected\",\"title\":\"Selected\",\"blueprint_id\":68,\"print_provider_id\":9,\"variants\":[{\"id\":1,\"title\":\"One size\"}],\"print_areas\":[{\"variant_ids\":[999],\"placeholders\":[]}]}"
                    : path.EndsWith("/blueprints/68.json", StringComparison.Ordinal)
                        ? "{\"id\":68,\"title\":\"Tee\"}"
                        : "[]";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        })) { BaseAddress = PrintifyCatalogClient.ApiBaseUri };

        var result = await new PrintifyCatalogClient(client).LoadSelectedProductsAsync("synthetic-key", 42, ["selected"], TestContext.Current.CancellationToken);

        Assert.Equal(PrintifyCatalogResultKind.UnexpectedResponse, result.Kind);
    }

    [Fact]
    public async Task LoadsBlueprintSummariesWithoutMutatingRequests()
    {
        var requests = new List<HttpRequestMessage>();
        using var client = new HttpClient(new Handler((request, _) =>
        {
            requests.Add(request);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("[{\"id\":68,\"title\":\"Tee\",\"description\":\"Cotton\",\"brand\":\"Gildan\",\"model\":\"5000\"}]")
            });
        })) { BaseAddress = PrintifyCatalogClient.CatalogBaseUri };

        var result = await new PrintifyCatalogClient(client).LoadBlueprintsAsync("synthetic-key", TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        var summary = Assert.Single(result.Blueprints!);
        Assert.Equal(68, summary.Id);
        Assert.Equal("Tee", summary.Title);
        var request = Assert.Single(requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://api.printify.com/v1/catalog/blueprints.json", request.RequestUri!.AbsoluteUri);
        Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
        Assert.Equal("synthetic-key", request.Headers.Authorization.Parameter);
        Assert.Null(client.DefaultRequestHeaders.Authorization);
    }

    [Fact]
    public async Task LoadsSelectedBlueprintProvidersVariantsAndPlaceholders()
    {
        using var client = new HttpClient(new Handler((request, _) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            var body = path.EndsWith("blueprints.json", StringComparison.Ordinal)
                ? "[{\"id\":68,\"title\":\"Tee\"}]"
                : path.EndsWith("print_providers.json", StringComparison.Ordinal)
                    ? "[{\"id\":9,\"title\":\"Provider\"}]"
                    : "[{\"id\":33719,\"title\":\"Black / M\",\"is_enabled\":true,\"is_available\":true,\"options\":[1],\"placeholders\":[{\"position\":\"front\",\"decoration_method\":\"dtg\",\"width\":4350,\"height\":5850}]}]";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        })) { BaseAddress = PrintifyCatalogClient.CatalogBaseUri };

        var result = await new PrintifyCatalogClient(client).LoadSelectedAsync("synthetic-key", [68], TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        var blueprint = Assert.Single(result.SelectedCatalog!);
        var provider = Assert.Single(blueprint.Providers);
        var variant = Assert.Single(provider.Variants);
        var placeholder = Assert.Single(variant.Placeholders);
        Assert.Equal(9, provider.Id);
        Assert.Equal(33719, variant.Id);
        Assert.Equal(4350, placeholder.Width);
        Assert.Equal(5850, placeholder.Height);
    }

    [Fact]
    public async Task LoadsBlueprintCatalogWhenResponseExceedsFourMegabytes()
    {
        var description = new string('x', 4 * 1024 * 1024 + 1);
        var body = "[{\"id\":68,\"title\":\"Tee\",\"description\":\"" + description + "\"}]";
        using var client = new HttpClient(new Handler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) })))
        { BaseAddress = PrintifyCatalogClient.CatalogBaseUri };

        var result = await new PrintifyCatalogClient(client).LoadBlueprintsAsync("synthetic-key", TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Equal(description.Length, Assert.Single(result.Blueprints!).Description!.Length);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, PrintifyCatalogResultKind.InvalidKey)]
    [InlineData(HttpStatusCode.Forbidden, PrintifyCatalogResultKind.PermissionDenied)]
    [InlineData(HttpStatusCode.TooManyRequests, PrintifyCatalogResultKind.RateLimited)]
    [InlineData(HttpStatusCode.ServiceUnavailable, PrintifyCatalogResultKind.NetworkFailure)]
    [InlineData(HttpStatusCode.Redirect, PrintifyCatalogResultKind.UnexpectedResponse)]
    public async Task MapsProviderFailuresWithoutLeakingResponseBody(HttpStatusCode status, PrintifyCatalogResultKind expected)
    {
        using var client = new HttpClient(new Handler((_, _) => Task.FromResult(
            new HttpResponseMessage(status) { Content = new StringContent("secret-sentinel") })))
        { BaseAddress = PrintifyCatalogClient.CatalogBaseUri };

        var result = await new PrintifyCatalogClient(client).LoadBlueprintsAsync("synthetic-key", TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Kind);
        Assert.DoesNotContain("secret-sentinel", result.Message);
    }

    [Fact]
    public async Task RejectsInvalidJsonAndOversizedResponses()
    {
        using var invalid = new HttpClient(new Handler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") })))
        { BaseAddress = PrintifyCatalogClient.CatalogBaseUri };
        Assert.Equal(PrintifyCatalogResultKind.UnexpectedResponse,
            (await new PrintifyCatalogClient(invalid).LoadBlueprintsAsync("key", TestContext.Current.CancellationToken)).Kind);

        using var oversized = new HttpClient(new Handler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(new string('x', 8 * 1024 * 1024 + 1)) })))
        { BaseAddress = PrintifyCatalogClient.CatalogBaseUri };
        Assert.Equal(PrintifyCatalogResultKind.UnexpectedResponse,
            (await new PrintifyCatalogClient(oversized).LoadBlueprintsAsync("key", TestContext.Current.CancellationToken)).Kind);
    }

    [Fact]
    public async Task HonorsCallerCancellationBeforeSendingARequest()
    {
        var calls = 0;
        using var client = new HttpClient(new Handler((_, _) =>
        {
            calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]") });
        })) { BaseAddress = PrintifyCatalogClient.CatalogBaseUri };

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            new PrintifyCatalogClient(client).LoadBlueprintsAsync("key", new CancellationToken(true)));
        Assert.Equal(0, calls);
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request, cancellationToken);
    }

    private sealed class InlineProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }
}
