#nullable enable

using System.Security.Claims;
using eShop.Ordering.API.Application.Queries;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using QueryOrder = eShop.Ordering.API.Application.Queries.Order;

namespace eShop.Ordering.API.Grpc;

[Authorize]
public sealed class OrderingGrpcService(IOrderQueries orderQueries) : Ordering.OrderingBase
{
    public override async Task<GetOrdersResponse> GetOrders(
        GetOrdersRequest request,
        ServerCallContext context)
    {
        var customerId = GetAuthenticatedCustomerId(context);
        var orders = await orderQueries.GetOrdersFromUserAsync(customerId);

        var response = new GetOrdersResponse();
        foreach (var order in orders)
        {
            var msg = new OrderSummaryMessage
            {
                OrderId = order.OrderId,
                OrderNumber = order.OrderNumber,
                Date = order.Date.ToUniversalTime().ToString("O"),
                Status = order.Status,
                PaymentMethod = order.PaymentMethod,
                PaymentStatus = order.PaymentStatus,
                Total = order.Total
            };
            msg.OrderItems.AddRange(order.OrderItems.Select(MapOrderItem));
            response.Orders.Add(msg);
        }

        return response;
    }

    public override async Task<OrderDetailMessage> GetOrderByNumber(
        GetOrderByNumberRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.OrderNumber))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "order_number is required."));
        }

        var customerId = GetAuthenticatedCustomerId(context);
        QueryOrder order;
        try
        {
            order = await orderQueries.GetOrderByNumberAsync(request.OrderNumber.Trim(), customerId);
        }
        catch (KeyNotFoundException)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "Order not found."));
        }

        var msg = new OrderDetailMessage
        {
            OrderId = order.OrderId,
            OrderNumber = order.OrderNumber,
            Date = order.Date.ToUniversalTime().ToString("O"),
            Status = order.Status,
            PaymentMethod = order.PaymentMethod,
            PaymentStatus = order.PaymentStatus,
            PaymentExpiresAt = order.PaymentExpiresAt?.ToUniversalTime().ToString("O") ?? string.Empty,
            Description = order.Description ?? string.Empty,
            ReceiverName = order.ReceiverName,
            ReceiverPhone = order.ReceiverPhone,
            Province = order.Province,
            District = order.District,
            Ward = order.Ward,
            StreetAddress = order.StreetAddress,
            PostalCode = order.PostalCode ?? string.Empty,
            Total = order.Total
        };
        msg.OrderItems.AddRange(order.OrderItems.Select(MapOrderItem));
        msg.StatusHistories.AddRange(order.StatusHistories.Select(h => new OrderStatusHistoryMessage
        {
            FromStatus = h.FromStatus ?? string.Empty,
            ToStatus = h.ToStatus,
            Note = h.Note ?? string.Empty,
            ChangedBy = h.ChangedBy,
            CreatedAt = h.CreatedAt.ToUniversalTime().ToString("O")
        }));

        return msg;
    }

    private static Guid GetAuthenticatedCustomerId(ServerCallContext context)
    {
        var user = context.GetHttpContext().User;
        var rawId = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
        if (!Guid.TryParse(rawId, out var customerId))
        {
            throw new RpcException(new Status(StatusCode.Unauthenticated, "Invalid or missing user identity claim."));
        }

        return customerId;
    }

    private static OrderItemMessage MapOrderItem(Orderitem item) => new()
    {
        ProductId = item.ProductId.ToString(),
        VariantId = item.VariantId.ToString(),
        Sku = item.Sku,
        ProductName = item.ProductName,
        Units = item.Units,
        UnitPrice = item.UnitPrice,
        Discount = item.Discount,
        PictureUrl = item.PictureUrl ?? string.Empty
    };
}
