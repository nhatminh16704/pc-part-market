using eShop.Inventory.API.Infrastructure;
using eShop.Inventory.API.IntegrationEvents.EventHandling;
using eShop.ServiceDefaults;
using FluentValidation;
using MassTransit;

namespace eShop.Inventory.API.Extensions;

public static class Extensions
{
    public static void AddApplicationServices(this IHostApplicationBuilder builder)
    {
        builder.AddDefaultAuthentication();

        builder.Services.AddAuthorizationBuilder()
            .AddPolicy("StaffOrAdmin", policy =>
                policy.RequireClaim("user_type", "STAFF", "ADMIN"));

        builder.AddNpgsqlDbContext<InventoryContext>("inventorydb");
        builder.Services.AddMigration<InventoryContext, InventoryContextSeed>();

        builder.Services.AddHttpClient("catalog-api", client =>
        {
            client.BaseAddress = new Uri("http://catalog-api");
        });

        builder.AddMassTransitEventBus("eventbus", x =>
        {
            x.AddEntityFrameworkOutbox<InventoryContext>(o =>
            {
                o.UsePostgres();
                o.UseBusOutbox();
                o.QueryDelay = TimeSpan.FromSeconds(1);
            });

            x.AddConsumer<ReserveStockConsumer>();
            x.AddConsumer<CommitStockConsumer>();
            x.AddConsumer<ReleaseStockConsumer>();
            x.AddConsumer<ProductVariantSyncedConsumer>();

            x.AddConfigureEndpointsCallback((context, name, cfg) =>
            {
                cfg.UseEntityFrameworkOutbox<InventoryContext>(context);
            });
        });

        builder.Services.AddValidatorsFromAssemblyContaining<Program>();
        builder.Services.AddOpenApi();
    }
}

