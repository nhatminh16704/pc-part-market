namespace eShop.Ordering.API.Application.DomainEventHandlers;

public class OrderStatusChangedToPendingDomainEventHandler
    : INotificationHandler<OrderStatusChangedToPendingDomainEvent>
{
    private readonly IOrderRepository _orderRepository;
    private readonly ILogger _logger;
    private readonly IPublishEndpoint _publishEndpoint;

    public OrderStatusChangedToPendingDomainEventHandler(
        IOrderRepository orderRepository,
        ILogger<OrderStatusChangedToPendingDomainEventHandler> logger,
        IPublishEndpoint publishEndpoint)
    {
        _orderRepository = orderRepository ?? throw new ArgumentNullException(nameof(orderRepository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _publishEndpoint = publishEndpoint ?? throw new ArgumentNullException(nameof(publishEndpoint));
    }

    public async Task Handle(OrderStatusChangedToPendingDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        OrderingApiTrace.LogOrderStatusUpdated(_logger, domainEvent.OrderId, OrderStatus.Pending);

        var order = await _orderRepository.GetAsync(domainEvent.OrderId);
        if (order is null) return;

        var orderStockList = domainEvent.OrderItems
            .Select(orderItem => new OrderStockItem(orderItem.ProductId, orderItem.VariantId, orderItem.Units));

        var integrationEvent = new OrderStatusChangedToPendingIntegrationEvent(
            order.Id,
            order.OrderStatus,
            order.Address.ReceiverName,
            order.CustomerId.ToString(),
            orderStockList);

        await _publishEndpoint.Publish(integrationEvent, cancellationToken);
    }
}
