using MassTransit;
using eShop.Contracts;

namespace eShop.Ordering.API.Application.IntegrationEvents.EventHandling;

public class OrderStockConfirmedConsumer(
    IMediator mediator,
    ILogger<OrderStockConfirmedConsumer> logger) :
    IConsumer<OrderStockConfirmedEvent>
{
    public async Task Consume(ConsumeContext<OrderStockConfirmedEvent> context)
    {
        var @event = context.Message;
        logger.LogInformation("Handling integration event: {IntegrationEventId} - ({@IntegrationEvent})", @event.Id, @event);

        var command = new SetStockConfirmedOrderStatusCommand(@event.OrderId);

        logger.LogInformation(
            "Sending command: {CommandName} - {IdProperty}: {CommandId} ({@Command})",
            command.GetGenericTypeName(),
            nameof(command.OrderNumber),
            command.OrderNumber,
            command);

        await mediator.Send(command);
    }
}

