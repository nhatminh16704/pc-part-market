using eShop.Payment.API.Infrastructure;
using eShop.Payment.API.IntegrationEvents.EventHandling;
using eShop.Payment.API.Options;
using eShop.ServiceDefaults;
using MassTransit;

namespace eShop.Payment.API.Extensions;

public static class Extensions
{
    public static void AddApplicationServices(this IHostApplicationBuilder builder)
    {
        builder.AddDefaultAuthentication();

        builder.Services.Configure<StripeOptions>(
            builder.Configuration.GetSection(StripeOptions.SectionName));

        builder.AddNpgsqlDbContext<PaymentContext>("paymentdb");
        builder.Services.AddMigration<PaymentContext>();

        builder.AddMassTransitEventBus("eventbus", x =>
        {
            x.AddEntityFrameworkOutbox<PaymentContext>(o =>
            {
                o.UsePostgres();
                o.UseBusOutbox();
                o.QueryDelay = TimeSpan.FromSeconds(1);
            });

            x.AddConsumer<OrderAwaitingPaymentConsumer>();
            x.AddConsumer<OrderCancelledConsumer>();

            x.AddConfigureEndpointsCallback((context, name, cfg) =>
            {
                cfg.UseEntityFrameworkOutbox<PaymentContext>(context);
            });
        });

        builder.Services.AddOpenApi();
    }
}

