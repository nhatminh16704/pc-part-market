using eShop.Catalog.API.Common;
using eShop.Catalog.API.Services;
using eShop.BuildingBlocks.Web.Rbac;
using FluentValidation;
using MassTransit;

public static class Extensions
{
    public static void AddApplicationServices(this IHostApplicationBuilder builder)
    {
        builder.AddDefaultAuthentication();
        builder.AddRbacAuthorization();

        // Avoid loading full database config and migrations if startup
        // is being invoked from build-time OpenAPI generation
        if (builder.Environment.IsBuild())
        {
            builder.Services.AddAuthentication();
            builder.Services.AddDbContext<CatalogContext>();
#pragma warning disable EXTEXP0018
            builder.Services.AddHybridCache();
#pragma warning restore EXTEXP0018
            builder.Services.AddSingleton<ICacheInvalidator, RedisCacheInvalidator>();
            builder.Services.AddScoped<ICatalogAI, CatalogAI>();
            return;
        }

        builder.AddNpgsqlDbContext<CatalogContext>("catalogdb", configureDbContextOptions: dbContextOptionsBuilder =>
        {
            dbContextOptionsBuilder.UseNpgsql(builder =>
            {
                builder.UseVector();
                builder.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            });
            dbContextOptionsBuilder.ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning));
        });

        // REVIEW: This is done for development ease but shouldn't be here in production
        builder.Services.AddMigration<CatalogContext, CatalogContextSeed>();

        builder.AddMassTransitEventBus("eventbus", x =>
        {
            x.AddEntityFrameworkOutbox<CatalogContext>(o =>
            {
                o.UsePostgres();
                o.UseBusOutbox();
            });

            x.AddConfigureEndpointsCallback((context, name, cfg) =>
            {
                cfg.UseEntityFrameworkOutbox<CatalogContext>(context);
            });
        });

        builder.Services.AddOptions<CatalogOptions>()
            .BindConfiguration(nameof(CatalogOptions));

        var aiGrpcUrl = builder.Configuration["AI:GrpcUrl"] ?? "http://localhost:5250";
#pragma warning disable EXTEXP0001
        builder.Services.AddGrpcClient<eShop.AIService.Grpc.EmbeddingService.EmbeddingServiceClient>(client =>
        {
            client.Address = new Uri(aiGrpcUrl);
        })
        .RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001

        builder.Services.AddScoped<ICatalogAI, CatalogAI>();
        builder.Services.AddValidatorsFromAssemblyContaining<Program>();

        builder.AddRedisDistributedCache("redis");

#pragma warning disable EXTEXP0018
        builder.Services.AddHybridCache(options =>
        {
            options.DefaultEntryOptions = new Microsoft.Extensions.Caching.Hybrid.HybridCacheEntryOptions
            {
                LocalCacheExpiration = TimeSpan.FromMinutes(5),
                Expiration = TimeSpan.FromMinutes(30)
            };
        });
#pragma warning restore EXTEXP0018

        builder.Services.AddSingleton<RedisCacheInvalidator>();
        builder.Services.AddSingleton<ICacheInvalidator>(sp => sp.GetRequiredService<RedisCacheInvalidator>());
        builder.Services.AddHostedService(sp => sp.GetRequiredService<RedisCacheInvalidator>());
    }
}
