using eShop.Basket.API.Repositories;
using eShop.Basket.API.IntegrationEvents.EventHandling;
using eShop.Basket.API.Services;
using MassTransit;

namespace eShop.Basket.API.Extensions;

public static class Extensions
{
    public static void AddApplicationServices(this IHostApplicationBuilder builder)
    {
        builder.AddDefaultAuthentication();

        builder.AddRedisClient("redis");

        builder.Services.AddSingleton<IBasketRepository, RedisBasketRepository>();

#pragma warning disable EXTEXP0001
        builder.Services.AddGrpcClient<eShop.Catalog.API.Grpc.Catalog.CatalogClient>(client =>
        {
            client.Address = new("http://_grpc.catalog-api");
        })
        .RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001

        builder.Services.AddScoped<ICatalogApiClient, CatalogGrpcClient>();

        builder.AddMassTransitEventBus("eventbus", x =>
        {
            x.AddConsumer<OrderStartedIntegrationEventHandler>();
        });
    }
}
