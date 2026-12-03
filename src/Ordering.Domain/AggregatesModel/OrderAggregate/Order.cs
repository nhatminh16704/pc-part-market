#nullable enable

using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;

namespace eShop.Ordering.Domain.AggregatesModel.OrderAggregate;

public class Order : Entity, IAggregateRoot
{
    private const string OrderNumberAlphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";

    public string OrderNumber { get; private set; } = string.Empty;

    public DateTime OrderDate { get; private set; }

    [Required]
    public Address Address { get; private set; } = null!;

    public Guid CustomerId { get; private set; }

    public PaymentMethod PaymentMethod { get; private set; }

    public PaymentStatus PaymentStatus { get; private set; }

    public OrderStatus OrderStatus { get; private set; }

    public DateTime? PaymentExpiresAt { get; private set; }

    public bool ClearBasket { get; private set; } = true;

    public string? Description { get; private set; }

#pragma warning disable CS0414
    private bool _isDraft;
#pragma warning restore CS0414

    private readonly List<OrderItem> _orderItems;

    public IReadOnlyCollection<OrderItem> OrderItems => _orderItems.AsReadOnly();

    private readonly List<OrderStatusHistory> _statusHistories;

    public IReadOnlyCollection<OrderStatusHistory> StatusHistories => _statusHistories.AsReadOnly();

    public static Order NewDraft()
    {
        return new Order
        {
            _isDraft = true
        };
    }

    protected Order()
    {
        _orderItems = new List<OrderItem>();
        _statusHistories = new List<OrderStatusHistory>();
        _isDraft = false;
    }

    public Order(Guid customerId, Address address, PaymentMethod paymentMethod, string? description = null, bool clearBasket = true) : this()
    {
        CustomerId = customerId != Guid.Empty ? customerId : throw new OrderingDomainException("CustomerId is required.");
        Address = address ?? throw new ArgumentNullException(nameof(address));
        PaymentMethod = paymentMethod;
        PaymentStatus = PaymentStatus.Unpaid;
        OrderStatus = OrderStatus.Pending;
        OrderDate = DateTime.UtcNow;
        OrderNumber = GenerateOrderNumber(OrderDate);
        Description = description;
        ClearBasket = clearBasket;

        RecordStatusChange(null, OrderStatus.Pending, "Order created.", customerId.ToString());
        AddDomainEvent(new OrderStartedDomainEvent(this, customerId));
    }

    public void AddOrderItem(
        Guid productId,
        Guid variantId,
        string sku,
        string productName,
        long unitPrice,
        long discount,
        string? pictureUrl,
        int units = 1)
    {
        var existingOrderForVariant = _orderItems.SingleOrDefault(o => o.VariantId == variantId);

        if (existingOrderForVariant != null)
        {
            if (discount > existingOrderForVariant.Discount)
            {
                existingOrderForVariant.SetNewDiscount(discount);
            }

            existingOrderForVariant.AddUnits(units);
        }
        else
        {
            var orderItem = new OrderItem(productId, variantId, sku, productName, unitPrice, discount, pictureUrl, units);
            _orderItems.Add(orderItem);
        }
    }

    public void RequestStockValidation()
    {
        if (OrderStatus == OrderStatus.Pending)
        {
            AddDomainEvent(new OrderStatusChangedToPendingDomainEvent(Id, _orderItems));
        }
    }

    public void SetStockConfirmedStatus()
    {
        if (OrderStatus == OrderStatus.Pending)
        {
            var prev = OrderStatus;
            AddDomainEvent(new OrderStatusChangedToStockConfirmedDomainEvent(Id));

            if (PaymentMethod == PaymentMethod.STRIPE)
            {
                OrderStatus = OrderStatus.AwaitingPayment;
                PaymentExpiresAt = DateTime.UtcNow.AddMinutes(30);
                Description = "Stock confirmed, awaiting payment.";
                RecordStatusChange(prev, OrderStatus.AwaitingPayment, Description);
            }
            else
            {
                OrderStatus = OrderStatus.StockConfirmed;
                Description = "All the items were confirmed with available stock.";
                RecordStatusChange(prev, OrderStatus.StockConfirmed, Description);
            }
        }
    }

    public void SetPaidStatus()
    {
        if (OrderStatus == OrderStatus.AwaitingPayment || OrderStatus == OrderStatus.StockConfirmed)
        {
            var prev = OrderStatus;
            AddDomainEvent(new OrderStatusChangedToPaidDomainEvent(Id, OrderItems));

            PaymentStatus = PaymentStatus.Paid;
            PaymentExpiresAt = null;
            OrderStatus = OrderStatus.Paid;
            Description = "Payment confirmed.";
            RecordStatusChange(prev, OrderStatus.Paid, Description);
        }
    }

    public void SetPaymentFailedStatus()
    {
        if (OrderStatus == OrderStatus.Cancelled)
        {
            return;
        }

        SetCancelledStatus("Payment failed.");
        PaymentStatus = PaymentStatus.Failed;
    }

    public void SetShippedStatus()
    {
        var canShip = OrderStatus == OrderStatus.Paid ||
                      (PaymentMethod == PaymentMethod.COD && OrderStatus == OrderStatus.StockConfirmed);

        if (!canShip)
        {
            StatusChangeException(OrderStatus.Shipped);
        }

        var prev = OrderStatus;
        OrderStatus = OrderStatus.Shipped;
        Description = "The order was shipped.";
        RecordStatusChange(prev, OrderStatus.Shipped, Description);
        AddDomainEvent(new OrderShippedDomainEvent(this));
    }

    public void SetDeliveredStatus()
    {
        if (OrderStatus != OrderStatus.Shipped)
        {
            StatusChangeException(OrderStatus.Delivered);
        }

        var prev = OrderStatus;
        OrderStatus = OrderStatus.Delivered;
        if (PaymentMethod == PaymentMethod.COD && PaymentStatus == PaymentStatus.Unpaid)
        {
            PaymentStatus = PaymentStatus.Paid;
            AddDomainEvent(new OrderStatusChangedToPaidDomainEvent(Id, OrderItems));
        }

        Description = "The order was delivered.";
        RecordStatusChange(prev, OrderStatus.Delivered, Description);
    }

    public void SetCancelledStatus(string? reason = null, string? changedBy = null)
    {
        if (OrderStatus == OrderStatus.Cancelled)
        {
            return;
        }

        if (OrderStatus == OrderStatus.Paid ||
            OrderStatus == OrderStatus.Shipped ||
            OrderStatus == OrderStatus.Delivered)
        {
            StatusChangeException(OrderStatus.Cancelled);
        }

        var prev = OrderStatus;
        OrderStatus = OrderStatus.Cancelled;
        Description = string.IsNullOrWhiteSpace(reason) ? "The order was cancelled." : reason;
        RecordStatusChange(prev, OrderStatus.Cancelled, Description, changedBy);
        AddDomainEvent(new OrderCancelledDomainEvent(this));
    }

    public void SetCancelledStatusWhenStockIsRejected(IEnumerable<Guid> orderStockRejectedVariants)
    {
        if (OrderStatus == OrderStatus.Pending)
        {
            var prev = OrderStatus;
            OrderStatus = OrderStatus.Cancelled;

            var itemsStockRejectedProductNames = OrderItems
                .Where(c => orderStockRejectedVariants.Contains(c.VariantId))
                .Select(c => c.ProductName);

            var itemsStockRejectedDescription = string.Join(", ", itemsStockRejectedProductNames);
            Description = $"The product items don't have stock: ({itemsStockRejectedDescription}).";
            RecordStatusChange(prev, OrderStatus.Cancelled, Description);
        }
    }

    private void RecordStatusChange(OrderStatus? fromStatus, OrderStatus toStatus, string? note = null, string? changedBy = null)
    {
        _statusHistories.Add(new OrderStatusHistory(fromStatus, toStatus, note, changedBy));
    }

    private void StatusChangeException(OrderStatus orderStatusToChange)
    {
        throw new OrderingDomainException($"Is not possible to change the order status from {OrderStatus} to {orderStatusToChange}.");
    }

    private static string GenerateOrderNumber(DateTime utcNow)
    {
        var suffix = RandomNumberGenerator.GetString(OrderNumberAlphabet, 6);
        return $"ORD-{utcNow:yyMMdd}-{suffix}";
    }

    public long GetTotal() => _orderItems.Sum(o => (o.Units * o.UnitPrice) - o.Discount);
}
