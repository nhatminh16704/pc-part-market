using MassTransit;
using eShop.Contracts;

namespace eShop.Ordering.API.Application.IntegrationEvents.EventHandling;

public class OrderPaymentSucceededConsumer(
    IMediator mediator,
    ILogger<OrderPaymentSucceededConsumer> logger) :
    IConsumer<OrderPaymentSucceededEvent>
{
    public async Task Consume(ConsumeContext<OrderPaymentSucceededEvent> context)
    {
        var @event = context.Message;
        logger.LogInformation("Handling integration event: {IntegrationEventId} - ({@IntegrationEvent})", @event.Id, @event);

        var command = new SetPaidOrderStatusCommand(@event.OrderId);

        logger.LogInformation(
            "Sending command: {CommandName} - {IdProperty}: {CommandId} ({@Command})",
            command.GetGenericTypeName(),
            nameof(command.OrderNumber),
            command.OrderNumber,
            command);

        await mediator.Send(command);
    }
}

