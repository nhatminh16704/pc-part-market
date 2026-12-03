using FluentValidation;

internal static class Extensions
{
    public static void AddApplicationServices(this IHostApplicationBuilder builder)
    {
        var services = builder.Services;
        
        // Add the authentication services to DI
        builder.AddDefaultAuthentication();

        // Pooling is disabled because of the following error:
        // Unhandled exception. System.InvalidOperationException:
        // The DbContext of type 'OrderingContext' cannot be pooled because it does not have a public constructor accepting a single parameter of type DbContextOptions or has more than one constructor.
        services.AddDbContext<OrderingContext>(options =>
        {
            options.UseNpgsql(builder.Configuration.GetConnectionString("orderingdb"), npgsqlOptions =>
            {
                npgsqlOptions.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            });
        });
        builder.EnrichNpgsqlDbContext<OrderingContext>();

        services.AddMigration<OrderingContext, OrderingContextSeed>();

        builder.AddMassTransitEventBus("eventbus", x =>
        {
            x.AddEntityFrameworkOutbox<OrderingContext>(o =>
            {
                o.UsePostgres();
                o.UseBusOutbox();
            });

            x.AddConfigureEndpointsCallback((context, name, cfg) =>
            {
                cfg.UseEntityFrameworkOutbox<OrderingContext>(context);
            });

            x.AddConsumer<OrderStockConfirmedIntegrationEventHandler>();
            x.AddConsumer<OrderStockRejectedIntegrationEventHandler>();
            x.AddConsumer<OrderPaymentFailedIntegrationEventHandler>();
            x.AddConsumer<OrderPaymentSucceededIntegrationEventHandler>();
        });

        services.AddHttpContextAccessor();
        services.AddTransient<IIdentityService, IdentityService>();
        services.AddHostedService<ExpiredPaymentCleanupService>();

        // Configure mediatR
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssemblyContaining(typeof(Program));

            cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidatorBehavior<,>));
            cfg.AddOpenBehavior(typeof(TransactionBehavior<,>));
        });

        // Register the command validators for the validator behavior (validators based on FluentValidation library)
        services.AddValidatorsFromAssemblyContaining<CancelOrderCommandValidator>();

        builder.AddRedisClient("redis");

        services.AddSingleton<ICheckoutSessionRepository, RedisCheckoutSessionRepository>();

        var catalogGrpcUrl = builder.Configuration["Catalog:GrpcUrl"] ?? "http://_grpc.catalog-api";
#pragma warning disable EXTEXP0001
        services.AddGrpcClient<eShop.Catalog.API.Grpc.Catalog.CatalogClient>(client =>
        {
            client.Address = new(catalogGrpcUrl);
        })
        .RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
        services.AddScoped<ICatalogApiClient, CatalogGrpcClient>();
        services.AddHttpClient<IInventoryApiClient, InventoryHttpClient>(client =>
        {
            client.BaseAddress = new Uri("http://inventory-api");
        });

        services.AddScoped<IOrderQueries, OrderQueries>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IRequestManager, RequestManager>();
    }
}
