using MassTransit;
using Microsoft.Extensions.Options;
using eShop.Contracts;

namespace eShop.PaymentProcessor.IntegrationEvents.EventHandling;

public class ProcessOrderPaymentConsumer(
    IPublishEndpoint publishEndpoint,
    IOptionsMonitor<PaymentOptions> options,
    ILogger<ProcessOrderPaymentConsumer> logger) :
    IConsumer<OrderAwaitingPaymentEvent>
{
    public async Task Consume(ConsumeContext<OrderAwaitingPaymentEvent> context)
    {
        var @event = context.Message;
        logger.LogInformation("Handling integration event: {IntegrationEventId} - ({@IntegrationEvent})", @event.Id, @event);

        IntegrationEvent orderPaymentEvent = options.CurrentValue.PaymentSucceeded
            ? new OrderPaymentSucceededEvent(@event.OrderId)
            : new OrderPaymentFailedEvent(@event.OrderId);

        logger.LogInformation("Publishing integration event: {IntegrationEventId} - ({@IntegrationEvent})", orderPaymentEvent.Id, orderPaymentEvent);

        await publishEndpoint.Publish(orderPaymentEvent);
    }
}

