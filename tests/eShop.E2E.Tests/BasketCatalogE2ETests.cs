using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace eShop.E2E.Tests;

public sealed class BasketCatalogE2ETests : IAsyncLifetime
{
    private DistributedApplication? _app;
    private HttpClient? _gatewayClient;

    public async ValueTask InitializeAsync()
    {
        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.eShop_AppHost>(
            ["--environment=Development"]);

        // Remove non-.NET frontend/AI executables so backend E2E tests don't require Python/Node
        var toRemove = appHost.Resources
            .Where(r => r.Name is "webapp" or "adminapp" or "ai-service")
            .ToList();
        foreach (var resource in toRemove)
        {
            appHost.Resources.Remove(resource);
        }

        _app = await appHost.BuildAsync();
        await _app.StartAsync();

        var rns = _app.Services.GetRequiredService<ResourceNotificationService>();
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        await rns.WaitForResourceAsync("catalog-api", KnownResourceStates.Running, cts.Token);
        await rns.WaitForResourceAsync("basket-api", KnownResourceStates.Running, cts.Token);
        await rns.WaitForResourceAsync("gateway", KnownResourceStates.Running, cts.Token);

        _gatewayClient = _app.CreateHttpClient("gateway");
    }

    public async ValueTask DisposeAsync()
    {
        _gatewayClient?.Dispose();
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    [Fact]
    public async Task Gateway_Catalog_And_Basket_AddItem_Via_Grpc_Succeeds()
    {
        Assert.NotNull(_gatewayClient);
        var ct = TestContext.Current.CancellationToken;

        // 1. Verify YARP Gateway routes HTTP/1.1 REST requests to Catalog.API http endpoint (not gRPC 5232)
        var categoriesResponse = await _gatewayClient.GetAsync("/api/v1/catalog/categories", ct);
        Assert.Equal(HttpStatusCode.OK, categoriesResponse.StatusCode);

        var productsResponse = await _gatewayClient.GetAsync("/api/v1/catalog/products?pageIndex=0&pageSize=5", ct);
        Assert.Equal(HttpStatusCode.OK, productsResponse.StatusCode);

        using var productsJson = await JsonDocument.ParseAsync(
            await productsResponse.Content.ReadAsStreamAsync(ct),
            cancellationToken: ct);

        var firstProduct = productsJson.RootElement.GetProperty("data")[0];
        var productId = firstProduct.GetProperty("id").GetGuid();
        var variantId = firstProduct.GetProperty("variants")[0].GetProperty("id").GetGuid();

        // 2. Verify Basket.API -> Catalog.API gRPC (h2c port 5232) succeeds when adding item
        var buyerId = $"e2e-{Guid.NewGuid():N}";
        using var addRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/basket/items")
        {
            Content = JsonContent.Create(new
            {
                productId,
                variantId,
                quantity = 1
            })
        };
        addRequest.Headers.Add("X-Buyer-Id", buyerId);

        var addResponse = await _gatewayClient.SendAsync(addRequest, ct);
        var addBody = await addResponse.Content.ReadAsStringAsync(ct);
        Assert.True(
            addResponse.StatusCode == HttpStatusCode.OK,
            $"Expected 200 OK from /api/v1/basket/items, got {(int)addResponse.StatusCode}: {addBody}");

        using var basketJson = JsonDocument.Parse(addBody);
        var items = basketJson.RootElement.GetProperty("items");
        Assert.True(items.GetArrayLength() >= 1);
        Assert.Equal(variantId, items[0].GetProperty("variantId").GetGuid());
    }
}

