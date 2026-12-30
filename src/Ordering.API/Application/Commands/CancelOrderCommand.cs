using System.Text.Json.Serialization;

namespace eShop.Ordering.API.Application.Commands;

public record CancelOrderCommand(
    int OrderNumber,
    [property: JsonIgnore] Guid? ExpectedCustomerId = null) : IRequest<bool>;

