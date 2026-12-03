#nullable enable

namespace eShop.Ordering.API.Application.Commands;

using eShop.Ordering.API.Application.Models;

public record CreateOrderResult(bool Succeeded, int OrderId = 0, string OrderNumber = "");

[DataContract]
public class CreateOrderCommand : IRequest<CreateOrderResult>
{
    [DataMember]
    private readonly List<OrderItemDTO> _orderItems;

    [DataMember]
    public Guid CustomerId { get; private set; }

    [DataMember]
    public string ReceiverName { get; private set; } = string.Empty;

    [DataMember]
    public string ReceiverPhone { get; private set; } = string.Empty;

    [DataMember]
    public string Province { get; private set; } = string.Empty;

    [DataMember]
    public string District { get; private set; } = string.Empty;

    [DataMember]
    public string Ward { get; private set; } = string.Empty;

    [DataMember]
    public string StreetAddress { get; private set; } = string.Empty;

    [DataMember]
    public string? PostalCode { get; private set; }

    [DataMember]
    public PaymentMethod PaymentMethod { get; private set; }

    [DataMember]
    public string? Description { get; private set; }

    [DataMember]
    public bool ClearBasket { get; private set; } = true;

    [DataMember]
    public IReadOnlyCollection<Guid>? OrderedVariantIds { get; private set; }

    [DataMember]
    public IEnumerable<OrderItemDTO> OrderItems => _orderItems;

    public CreateOrderCommand()
    {
        _orderItems = new List<OrderItemDTO>();
    }

    public CreateOrderCommand(
        IEnumerable<OrderItemDTO> orderItems,
        Guid customerId,
        string receiverName,
        string receiverPhone,
        string province,
        string district,
        string ward,
        string streetAddress,
        string? postalCode,
        PaymentMethod paymentMethod,
        string? description = null,
        bool clearBasket = true,
        IReadOnlyCollection<Guid>? orderedVariantIds = null)
    {
        _orderItems = orderItems.ToList();
        CustomerId = customerId;
        ReceiverName = receiverName;
        ReceiverPhone = receiverPhone;
        Province = province;
        District = district;
        Ward = ward;
        StreetAddress = streetAddress;
        PostalCode = postalCode;
        PaymentMethod = paymentMethod;
        Description = description;
        ClearBasket = clearBasket;
        OrderedVariantIds = orderedVariantIds;
    }
}
