namespace eShop.Ordering.API.Application.DomainEventHandlers;

public class OrderStatusChangedToStockConfirmedDomainEventHandler
    : INotificationHandler<OrderStatusChangedToStockConfirmedDomainEvent>
{
    private readonly IOrderRepository _orderRepository;
    private readonly ILogger _logger;
    private readonly IPublishEndpoint _publishEndpoint;

    public OrderStatusChangedToStockConfirmedDomainEventHandler(
        IOrderRepository orderRepository,
        ILogger<OrderStatusChangedToStockConfirmedDomainEventHandler> logger,
        IPublishEndpoint publishEndpoint)
    {
        _orderRepository = orderRepository ?? throw new ArgumentNullException(nameof(orderRepository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _publishEndpoint = publishEndpoint ?? throw new ArgumentNullException(nameof(publishEndpoint));
    }

    public async Task Handle(OrderStatusChangedToStockConfirmedDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        OrderingApiTrace.LogOrderStatusUpdated(_logger, domainEvent.OrderId, OrderStatus.StockConfirmed);

        var order = await _orderRepository.GetAsync(domainEvent.OrderId);
        if (order is null) return;

        if (order.PaymentMethod == PaymentMethod.STRIPE)
        {
            var integrationEvent = new OrderAwaitingPaymentEvent(
                order.Id,
                order.OrderStatus.ToString(),
                order.Address.ReceiverName,
                order.CustomerId.ToString(),
                order.OrderNumber,
                order.GetTotal(),
                order.PaymentExpiresAt);

            await _publishEndpoint.Publish(integrationEvent, cancellationToken);
            return;
        }

        if (order.ClearBasket)
        {
            var variantIds = order.OrderItems.Select(i => i.VariantId).Distinct().ToList();
            await _publishEndpoint.Publish(
                new ClearBasketEvent(order.CustomerId.ToString(), variantIds),
                cancellationToken);
        }
    }
}
