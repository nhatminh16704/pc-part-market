using MassTransit;
using eShop.Contracts;

namespace eShop.Ordering.API.Application.IntegrationEvents.EventHandling;

public class OrderStockRejectedConsumer(
    IMediator mediator,
    ILogger<OrderStockRejectedConsumer> logger) : IConsumer<OrderStockRejectedEvent>
{
    public async Task Consume(ConsumeContext<OrderStockRejectedEvent> context)
    {
        var @event = context.Message;
        logger.LogInformation("Handling integration event: {IntegrationEventId} - ({@IntegrationEvent})", @event.Id, @event);

        var orderStockRejectedItems = @event.OrderStockItems
            .FindAll(c => !c.HasStock)
            .Select(c => c.VariantId)
            .ToList();

        var command = new SetStockRejectedOrderStatusCommand(@event.OrderId, orderStockRejectedItems);

        logger.LogInformation(
            "Sending command: {CommandName} - {IdProperty}: {CommandId} ({@Command})",
            command.GetGenericTypeName(),
            nameof(command.OrderNumber),
            command.OrderNumber,
            command);

        await mediator.Send(command);
    }
}

