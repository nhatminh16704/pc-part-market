namespace eShop.Ordering.API.Application.DomainEventHandlers;

public class OrderStatusChangedToPaidDomainEventHandler : INotificationHandler<OrderStatusChangedToPaidDomainEvent>
{
    private readonly IOrderRepository _orderRepository;
    private readonly ILogger _logger;
    private readonly IPublishEndpoint _publishEndpoint;

    public OrderStatusChangedToPaidDomainEventHandler(
        IOrderRepository orderRepository,
        ILogger<OrderStatusChangedToPaidDomainEventHandler> logger,
        IPublishEndpoint publishEndpoint)
    {
        _orderRepository = orderRepository ?? throw new ArgumentNullException(nameof(orderRepository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _publishEndpoint = publishEndpoint ?? throw new ArgumentNullException(nameof(publishEndpoint));
    }

    public async Task Handle(OrderStatusChangedToPaidDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        OrderingApiTrace.LogOrderStatusUpdated(_logger, domainEvent.OrderId, OrderStatus.Paid);

        var order = await _orderRepository.GetAsync(domainEvent.OrderId);
        if (order is null) return;

        var orderStockList = domainEvent.OrderItems
            .Select(orderItem => new OrderStockItem(orderItem.ProductId, orderItem.VariantId, orderItem.Units));

        var integrationEvent = new OrderPaidEvent(
            domainEvent.OrderId,
            order.OrderStatus.ToString(),
            order.Address.ReceiverName,
            order.CustomerId.ToString(),
            orderStockList);

        await _publishEndpoint.Publish(integrationEvent, cancellationToken);

        if (order.PaymentMethod == PaymentMethod.STRIPE && order.ClearBasket)
        {
            var variantIds = domainEvent.OrderItems.Select(i => i.VariantId).Distinct().ToList();
            await _publishEndpoint.Publish(
                new ClearBasketEvent(order.CustomerId.ToString(), variantIds),
                cancellationToken);
        }
    }
}
