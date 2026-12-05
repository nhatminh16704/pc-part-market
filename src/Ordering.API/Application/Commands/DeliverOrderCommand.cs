namespace eShop.Ordering.API.Application.Commands;

public record DeliverOrderCommand(int OrderNumber) : IRequest<bool>;

