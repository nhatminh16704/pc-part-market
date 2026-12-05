namespace eShop.Ordering.API.Application.Commands;

public class DeliverOrderCommandHandler : IRequestHandler<DeliverOrderCommand, bool>
{
    private readonly IOrderRepository _orderRepository;

    public DeliverOrderCommandHandler(IOrderRepository orderRepository)
    {
        _orderRepository = orderRepository;
    }

    public async Task<bool> Handle(DeliverOrderCommand command, CancellationToken cancellationToken)
    {
        var orderToUpdate = await _orderRepository.GetAsync(command.OrderNumber);
        if (orderToUpdate == null)
        {
            return false;
        }

        orderToUpdate.SetDeliveredStatus();
        return await _orderRepository.SaveChangesAsync(cancellationToken) > 0;
    }
}

public class DeliverOrderIdentifiedCommandHandler : IdentifiedCommandHandler<DeliverOrderCommand, bool>
{
    public DeliverOrderIdentifiedCommandHandler(
        IMediator mediator,
        IRequestManager requestManager,
        ILogger<IdentifiedCommandHandler<DeliverOrderCommand, bool>> logger)
        : base(mediator, requestManager, logger)
    {
    }

    protected override bool CreateResultForDuplicateRequest()
    {
        return true;
    }
}

