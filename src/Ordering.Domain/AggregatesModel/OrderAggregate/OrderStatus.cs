using System.Text.Json.Serialization;

namespace eShop.Ordering.Domain.AggregatesModel.OrderAggregate;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OrderStatus
{
    Pending = 1,
    AwaitingPayment = 2,
    StockConfirmed = 3,
    Paid = 4,
    Shipped = 5,
    Delivered = 6,
    Cancelled = 7
}
