namespace eShop.Ordering.API.Application.Commands;

using eShop.Ordering.Domain.AggregatesModel.OrderAggregate;

public class CreateOrderCommandHandler : IRequestHandler<CreateOrderCommand, CreateOrderResult>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ILogger<CreateOrderCommandHandler> _logger;

    public CreateOrderCommandHandler(
        IPublishEndpoint publishEndpoint,
        IOrderRepository orderRepository,
        ILogger<CreateOrderCommandHandler> logger)
    {
        _orderRepository = orderRepository ?? throw new ArgumentNullException(nameof(orderRepository));
        _publishEndpoint = publishEndpoint ?? throw new ArgumentNullException(nameof(publishEndpoint));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<CreateOrderResult> Handle(CreateOrderCommand message, CancellationToken cancellationToken)
    {
        var address = new Address(
            message.ReceiverName,
            message.ReceiverPhone,
            message.Province,
            message.District,
            message.Ward,
            message.StreetAddress,
            message.PostalCode);

        var order = new Order(
            message.CustomerId,
            address,
            message.PaymentMethod,
            message.Description,
            message.ClearBasket);

        foreach (var item in message.OrderItems)
        {
            order.AddOrderItem(
                item.ProductId,
                item.VariantId,
                item.Sku,
                item.ProductName,
                item.UnitPrice,
                item.Discount,
                item.PictureUrl,
                item.Units);
        }

        _logger.LogInformation("Creating Order - Order: {@Order}", order);

        _orderRepository.Add(order);
        order.RequestStockValidation();

        var saved = await _orderRepository.UnitOfWork.SaveEntitiesAsync(cancellationToken);
        return saved
            ? new CreateOrderResult(true, order.Id, order.OrderNumber)
            : new CreateOrderResult(false);
    }
}

public class CreateOrderIdentifiedCommandHandler : IdentifiedCommandHandler<CreateOrderCommand, CreateOrderResult>
{
    public CreateOrderIdentifiedCommandHandler(
        IMediator mediator,
        IRequestManager requestManager,
        ILogger<IdentifiedCommandHandler<CreateOrderCommand, CreateOrderResult>> logger)
        : base(mediator, requestManager, logger)
    {
    }

    protected override CreateOrderResult CreateResultForDuplicateRequest()
    {
        return new CreateOrderResult(true);
    }
}
