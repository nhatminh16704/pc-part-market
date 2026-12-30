using Aspire.Hosting.Eventing;
using Aspire.Hosting.Lifecycle;
using Aspire.Hosting.Yarp;
using Aspire.Hosting.Yarp.Transforms;
using Yarp.ReverseProxy.Configuration;

namespace eShop.AppHost;

internal static class Extensions
{
    /// <summary>
    /// Adds a hook to set the ASPNETCORE_FORWARDEDHEADERS_ENABLED environment variable to true for all projects in the application.
    /// </summary>
    public static IDistributedApplicationBuilder AddForwardedHeaders(this IDistributedApplicationBuilder builder)
    {
        builder.Services.TryAddEventingSubscriber<AddForwardHeadersSubscriber>();
        return builder;
    }

    private class AddForwardHeadersSubscriber : IDistributedApplicationEventingSubscriber
    {
        public Task SubscribeAsync(IDistributedApplicationEventing eventing, DistributedApplicationExecutionContext executionContext, CancellationToken cancellationToken)
        {
            eventing.Subscribe<BeforeStartEvent>((@event, ct) =>
            {
                foreach (var p in @event.Model.GetProjectResources())
                {
                    p.Annotations.Add(new EnvironmentCallbackAnnotation(context =>
                    {
                        context.EnvironmentVariables["ASPNETCORE_FORWARDEDHEADERS_ENABLED"] = "true";
                    }));
                }

                return Task.CompletedTask;
            });

            return Task.CompletedTask;
        }
    }

    public static IResourceBuilder<YarpResource> ConfigureApiGatewayRoutes(this IResourceBuilder<YarpResource> builder,
        IResourceBuilder<ProjectResource> catalogApi,
        IResourceBuilder<ProjectResource> inventoryApi,
        IResourceBuilder<ProjectResource> basketApi,
        IResourceBuilder<ProjectResource> orderingApi,
        IResourceBuilder<ProjectResource> identityApi,
        IResourceBuilder<ProjectResource> customerApi,
        IResourceBuilder<ProjectResource> mediaApi,
        IResourceBuilder<ProjectResource> paymentApi,
        IResourceBuilder<ProjectResource> searchApi)
    {
        return builder.WithConfiguration(yarp =>
        {
            var catalogCluster = yarp.AddCluster(catalogApi.GetEndpoint("http"));
            var inventoryCluster = yarp.AddCluster(inventoryApi.GetEndpoint("http"));
            var basketCluster = yarp.AddCluster(basketApi);
            var orderingCluster = yarp.AddCluster(orderingApi.GetEndpoint("http"));
            var identityCluster = yarp.AddCluster(identityApi);
            var customerCluster = yarp.AddCluster(customerApi);
            var mediaCluster = yarp.AddCluster(mediaApi);
            var paymentCluster = yarp.AddCluster(paymentApi);
            var searchCluster = yarp.AddCluster(searchApi.GetEndpoint("http"));

            // Admin API routes
            yarp.AddRoute("/api/v1/admin/rbac/{*any}", identityCluster);
            yarp.AddRoute("/api/v1/admin/catalog/{*any}", catalogCluster);
            yarp.AddRoute("/api/v1/admin/inventory/{*any}", inventoryCluster);
            yarp.AddRoute("/api/v1/admin/orders/{*any}", orderingCluster);
            yarp.AddRoute("/api/v1/admin/customers/{*any}", customerCluster);

            // Catalog API routes
            yarp.AddRoute("/api/v1/catalog/{*any}", catalogCluster);
            yarp.AddRoute("/api/catalog/{*any}", catalogCluster);

            // Inventory API routes
            yarp.AddRoute("/api/v1/inventory/{*any}", inventoryCluster);

            // Basket API routes
            yarp.AddRoute("/api/v1/basket/{*any}", basketCluster);
            yarp.AddRoute("/api/basket/{*any}", basketCluster);

            // Ordering API routes
            yarp.AddRoute("/api/v1/orders/{*any}", orderingCluster);
            yarp.AddRoute("/api/orders/{*any}", orderingCluster);
            yarp.AddRoute("/api/v1/checkout-sessions/{*any}", orderingCluster);

            // Identity API routes
            yarp.AddRoute("/identity/{*any}", identityCluster)
                .WithTransformPathRemovePrefix("/identity");
            yarp.AddRoute("/api/v1/auth/{*any}", identityCluster);
            yarp.AddRoute("/api/auth/{*any}", identityCluster);

            // Customer API routes
            yarp.AddRoute("/api/v1/customers/{*any}", customerCluster);

            // Media API routes
            yarp.AddRoute("/api/v1/media/{*any}", mediaCluster);

            // Payment API routes
            yarp.AddRoute("/api/v1/payments/{*any}", paymentCluster);

            // Search API routes
            yarp.AddRoute("/api/v1/search/{*any}", searchCluster);
            yarp.AddRoute("/api/search/{*any}", searchCluster);
            // Mobile / Legacy compatibility routes
            yarp.AddRoute("/catalog-api/{*any}", catalogCluster)
                .WithTransformPathRemovePrefix("/catalog-api");
        });
    }

    public static IResourceBuilder<YarpResource> ConfigureMobileBffRoutes(this IResourceBuilder<YarpResource> builder,
        IResourceBuilder<ProjectResource> catalogApi,
        IResourceBuilder<ProjectResource> orderingApi,
        IResourceBuilder<ProjectResource> identityApi)
    {
        return builder.WithConfiguration(yarp =>
        {
            var catalogCluster = yarp.AddCluster(catalogApi.GetEndpoint("http"));

            // Catalog routes with /catalog-api prefix
            yarp.AddRoute("/catalog-api/api/catalog/{*any}", catalogCluster)
                .WithMatchRouteQueryParameter([new() { Name = "api-version", Values = ["1.0", "1", "2.0"], Mode = QueryParameterMatchMode.Exact }])
                .WithTransformPathRemovePrefix("/catalog-api");

            // Generic catalog direct route
            yarp.AddRoute("/api/catalog/{*any}", catalogCluster)
                .WithMatchRouteQueryParameter([new() { Name = "api-version", Values = ["1.0", "1", "2.0"], Mode = QueryParameterMatchMode.Exact }]);

            // Ordering routes
            yarp.AddRoute("/api/orders/{*any}", orderingApi.GetEndpoint("http"))
                .WithMatchRouteQueryParameter([new() { Name = "api-version", Values = ["1.0", "1"], Mode = QueryParameterMatchMode.Exact }]);

            // Identity routes
            yarp.AddRoute("/identity/{*any}", identityApi.GetEndpoint("http"))
                .WithTransformPathRemovePrefix("/identity");
        });
    }
}
