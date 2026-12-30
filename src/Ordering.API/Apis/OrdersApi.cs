#nullable enable

using eShop.BuildingBlocks.Web.Rbac;
using Microsoft.AspNetCore.Http.HttpResults;
using Order = eShop.Ordering.API.Application.Queries.Order;

public static class OrdersApi
{
    public static RouteGroupBuilder MapOrdersApiV1(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("api/v1/orders").HasApiVersion(1.0);

        api.MapPut("/cancel", CancelCustomerOrderAsync);
        api.MapGet("{orderId:int}", GetOrderAsync);
        api.MapGet("by-number/{orderNumber}", GetOrderByNumberAsync);
        api.MapGet("/", GetOrdersByUserAsync);
        api.MapPost("/draft", CreateOrderDraftAsync);

        var adminApi = app.MapGroup("api/v1/admin/orders")
            .HasApiVersion(1.0);
        adminApi.MapGet("/", GetAdminOrdersAsync).RequireAuthorization(Permissions.OrdersRead);
        adminApi.MapGet("/dashboard-stats", GetAdminDashboardStatsAsync).RequireAuthorization(Permissions.DashboardView);
        adminApi.MapGet("/customer-stats/{customerId:guid}", GetCustomerOrderStatsAsync).RequireAuthorization(Permissions.CustomersRead);
        adminApi.MapGet("{orderId:int}", GetAdminOrderAsync).RequireAuthorization(Permissions.OrdersRead);
        adminApi.MapPut("/ship", ShipOrderAsync).RequireAuthorization(Permissions.OrdersManage);
        adminApi.MapPut("/deliver", DeliverOrderAsync).RequireAuthorization(Permissions.OrdersManage);
        adminApi.MapPut("/cancel", CancelOrderAsync).RequireAuthorization(Permissions.OrdersManage);

        return api;
    }

    public static async Task<Results<Ok, BadRequest<string>, UnauthorizedHttpResult, NotFound, ProblemHttpResult>> CancelCustomerOrderAsync(
        [FromHeader(Name = "x-requestid")] Guid requestId,
        CancelOrderCommand command,
        [AsParameters] OrderServices services)
    {
        if (requestId == Guid.Empty)
        {
            return TypedResults.BadRequest("Empty GUID is not valid for request ID");
        }

        var userId = services.IdentityService.GetUserIdentity();
        if (!Guid.TryParse(userId, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        try
        {
            await services.Queries.GetOrderAsync(command.OrderNumber, customerId);
        }
        catch (KeyNotFoundException)
        {
            return TypedResults.NotFound();
        }

        var scopedCommand = command with { ExpectedCustomerId = customerId };
        var requestCancelOrder = new IdentifiedCommand<CancelOrderCommand, bool>(scopedCommand, requestId);

        services.Logger.LogInformation(
            "Sending command: {CommandName} - {IdProperty}: {CommandId} ({@Command})",
            requestCancelOrder.GetGenericTypeName(),
            nameof(requestCancelOrder.Command.OrderNumber),
            requestCancelOrder.Command.OrderNumber,
            requestCancelOrder);

        var commandResult = await services.Mediator.Send(requestCancelOrder);

        if (!commandResult)
        {
            return TypedResults.Problem(detail: "Cancel order failed to process.", statusCode: 500);
        }

        return TypedResults.Ok();
    }

    public static async Task<Results<Ok, BadRequest<string>, ProblemHttpResult>> CancelOrderAsync(
        [FromHeader(Name = "x-requestid")] Guid requestId,
        CancelOrderCommand command,
        [AsParameters] OrderServices services)
    {
        if (requestId == Guid.Empty)
        {
            return TypedResults.BadRequest("Empty GUID is not valid for request ID");
        }

        var requestCancelOrder = new IdentifiedCommand<CancelOrderCommand, bool>(command, requestId);

        services.Logger.LogInformation(
            "Sending command: {CommandName} - {IdProperty}: {CommandId} ({@Command})",
            requestCancelOrder.GetGenericTypeName(),
            nameof(requestCancelOrder.Command.OrderNumber),
            requestCancelOrder.Command.OrderNumber,
            requestCancelOrder);

        var commandResult = await services.Mediator.Send(requestCancelOrder);

        if (!commandResult)
        {
            return TypedResults.Problem(detail: "Cancel order failed to process.", statusCode: 500);
        }

        return TypedResults.Ok();
    }

    public static async Task<Results<Ok, BadRequest<string>, ProblemHttpResult>> ShipOrderAsync(
        [FromHeader(Name = "x-requestid")] Guid requestId,
        ShipOrderCommand command,
        [AsParameters] OrderServices services)
    {
        if (requestId == Guid.Empty)
        {
            return TypedResults.BadRequest("Empty GUID is not valid for request ID");
        }

        var requestShipOrder = new IdentifiedCommand<ShipOrderCommand, bool>(command, requestId);

        services.Logger.LogInformation(
            "Sending command: {CommandName} - {IdProperty}: {CommandId} ({@Command})",
            requestShipOrder.GetGenericTypeName(),
            nameof(requestShipOrder.Command.OrderNumber),
            requestShipOrder.Command.OrderNumber,
            requestShipOrder);

        var commandResult = await services.Mediator.Send(requestShipOrder);

        if (!commandResult)
        {
            return TypedResults.Problem(detail: "Ship order failed to process.", statusCode: 500);
        }

        return TypedResults.Ok();
    }

    public static async Task<Results<Ok, BadRequest<string>, ProblemHttpResult>> DeliverOrderAsync(
        [FromHeader(Name = "x-requestid")] Guid requestId,
        DeliverOrderCommand command,
        [AsParameters] OrderServices services)
    {
        if (requestId == Guid.Empty)
        {
            return TypedResults.BadRequest("Empty GUID is not valid for request ID");
        }

        var requestDeliverOrder = new IdentifiedCommand<DeliverOrderCommand, bool>(command, requestId);

        services.Logger.LogInformation(
            "Sending command: {CommandName} - {IdProperty}: {CommandId} ({@Command})",
            requestDeliverOrder.GetGenericTypeName(),
            nameof(requestDeliverOrder.Command.OrderNumber),
            requestDeliverOrder.Command.OrderNumber,
            requestDeliverOrder);

        var commandResult = await services.Mediator.Send(requestDeliverOrder);

        if (!commandResult)
        {
            return TypedResults.Problem(detail: "Deliver order failed to process.", statusCode: 500);
        }

        return TypedResults.Ok();
    }

    public static async Task<Ok<AdminOrdersPageResult>> GetAdminOrdersAsync(
        string? status,
        string? search,
        Guid? customerId = null,
        int page = 1,
        int pageSize = 20,
        [AsParameters] OrderServices services = default!)
    {
        var result = await services.Queries.GetAdminOrdersAsync(status, search, page, pageSize, customerId);
        return TypedResults.Ok(result);
    }

    public static async Task<Ok<CustomerOrderStats>> GetCustomerOrderStatsAsync(
        Guid customerId,
        [AsParameters] OrderServices services)
    {
        var stats = await services.Queries.GetCustomerOrderStatsAsync(customerId);
        return TypedResults.Ok(stats);
    }

    public static async Task<Ok<AdminDashboardStats>> GetAdminDashboardStatsAsync(
        [AsParameters] OrderServices services)
    {
        var stats = await services.Queries.GetAdminDashboardStatsAsync();
        return TypedResults.Ok(stats);
    }

    public static async Task<Results<Ok<Order>, NotFound>> GetAdminOrderAsync(int orderId, [AsParameters] OrderServices services)
    {
        try
        {
            var order = await services.Queries.GetOrderAsync(orderId);
            return TypedResults.Ok(order);
        }
        catch
        {
            return TypedResults.NotFound();
        }
    }

    public static async Task<Results<Ok<Order>, NotFound, UnauthorizedHttpResult>> GetOrderAsync(int orderId, [AsParameters] OrderServices services)
    {
        var userId = services.IdentityService.GetUserIdentity();
        if (!Guid.TryParse(userId, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        try
        {
            var order = await services.Queries.GetOrderAsync(orderId, customerId);
            return TypedResults.Ok(order);
        }
        catch
        {
            return TypedResults.NotFound();
        }
    }

    public static async Task<Results<Ok<Order>, NotFound, UnauthorizedHttpResult>> GetOrderByNumberAsync(string orderNumber, [AsParameters] OrderServices services)
    {
        var userId = services.IdentityService.GetUserIdentity();
        if (!Guid.TryParse(userId, out var customerId))
        {
            return TypedResults.Unauthorized();
        }

        try
        {
            var order = await services.Queries.GetOrderByNumberAsync(orderNumber, customerId);
            return TypedResults.Ok(order);
        }
        catch
        {
            return TypedResults.NotFound();
        }
    }

    public static async Task<Ok<IEnumerable<OrderSummary>>> GetOrdersByUserAsync([AsParameters] OrderServices services)
    {
        var userId = services.IdentityService.GetUserIdentity();
        if (!Guid.TryParse(userId, out var customerId))
        {
            return TypedResults.Ok<IEnumerable<OrderSummary>>([]);
        }

        var orders = await services.Queries.GetOrdersFromUserAsync(customerId);
        return TypedResults.Ok(orders);
    }

    public static async Task<OrderDraftDTO> CreateOrderDraftAsync(CreateOrderDraftCommand command, [AsParameters] OrderServices services)
    {
        services.Logger.LogInformation(
            "Sending command: {CommandName} - {IdProperty}: {CommandId} ({@Command})",
            command.GetGenericTypeName(),
            nameof(command.BuyerId),
            command.BuyerId,
            command);

        return await services.Mediator.Send(command);
    }
}
