namespace eShop.Ordering.UnitTests.Application;

using Microsoft.AspNetCore.Http.HttpResults;
using eShop.Ordering.API.Application.Queries;
using Order = eShop.Ordering.API.Application.Queries.Order;
using NSubstitute.ExceptionExtensions;

[TestClass]
public class OrdersWebApiTest
{
    private readonly IMediator _mediatorMock;
    private readonly IOrderQueries _orderQueriesMock;
    private readonly IIdentityService _identityServiceMock;
    private readonly ILogger<OrderServices> _loggerMock;

    public OrdersWebApiTest()
    {
        _mediatorMock = Substitute.For<IMediator>();
        _orderQueriesMock = Substitute.For<IOrderQueries>();
        _identityServiceMock = Substitute.For<IIdentityService>();
        _loggerMock = Substitute.For<ILogger<OrderServices>>();
    }

    [TestMethod]
    public async Task Cancel_order_with_requestId_success()
    {
        _mediatorMock.Send(Arg.Any<IdentifiedCommand<CancelOrderCommand, bool>>(), default)
            .Returns(Task.FromResult(true));

        var orderServices = new OrderServices(_mediatorMock, _orderQueriesMock, _identityServiceMock, _loggerMock);
        var result = await OrdersApi.CancelOrderAsync(Guid.NewGuid(), new CancelOrderCommand(1), orderServices);

        Assert.IsInstanceOfType<Ok>(result.Result);
    }

    [TestMethod]
    public async Task Cancel_order_bad_request()
    {
        _mediatorMock.Send(Arg.Any<IdentifiedCommand<CancelOrderCommand, bool>>(), default)
            .Returns(Task.FromResult(true));

        var orderServices = new OrderServices(_mediatorMock, _orderQueriesMock, _identityServiceMock, _loggerMock);
        var result = await OrdersApi.CancelOrderAsync(Guid.Empty, new CancelOrderCommand(1), orderServices);

        Assert.IsInstanceOfType<BadRequest<string>>(result.Result);
    }

    [TestMethod]
    public async Task Cancel_customer_order_unauthorized()
    {
        _identityServiceMock.GetUserIdentity().Returns(string.Empty);

        var orderServices = new OrderServices(_mediatorMock, _orderQueriesMock, _identityServiceMock, _loggerMock);
        var result = await OrdersApi.CancelCustomerOrderAsync(Guid.NewGuid(), new CancelOrderCommand(1), orderServices);

        Assert.IsInstanceOfType<UnauthorizedHttpResult>(result.Result);
        await _mediatorMock.DidNotReceive().Send(Arg.Any<IdentifiedCommand<CancelOrderCommand, bool>>(), default);
    }

    [TestMethod]
    public async Task Cancel_customer_order_not_owner_returns_not_found()
    {
        var customerId = Guid.NewGuid();
        _identityServiceMock.GetUserIdentity().Returns(customerId.ToString());
#pragma warning disable NS5003
        _orderQueriesMock.GetOrderAsync(1, customerId).Throws(new KeyNotFoundException());
#pragma warning restore NS5003

        var orderServices = new OrderServices(_mediatorMock, _orderQueriesMock, _identityServiceMock, _loggerMock);
        var result = await OrdersApi.CancelCustomerOrderAsync(Guid.NewGuid(), new CancelOrderCommand(1), orderServices);

        Assert.IsInstanceOfType<NotFound>(result.Result);
        await _mediatorMock.DidNotReceive().Send(Arg.Any<IdentifiedCommand<CancelOrderCommand, bool>>(), default);
    }

    [TestMethod]
    public async Task Cancel_customer_order_owner_success()
    {
        var customerId = Guid.NewGuid();
        _identityServiceMock.GetUserIdentity().Returns(customerId.ToString());
        _orderQueriesMock.GetOrderAsync(1, customerId).Returns(Task.FromResult(new Order()));
        _mediatorMock.Send(
                Arg.Is<IdentifiedCommand<CancelOrderCommand, bool>>(c =>
                    c.Command.OrderNumber == 1 && c.Command.ExpectedCustomerId == customerId),
                default)
            .Returns(Task.FromResult(true));

        var orderServices = new OrderServices(_mediatorMock, _orderQueriesMock, _identityServiceMock, _loggerMock);
        var result = await OrdersApi.CancelCustomerOrderAsync(Guid.NewGuid(), new CancelOrderCommand(1), orderServices);

        Assert.IsInstanceOfType<Ok>(result.Result);
    }

    [TestMethod]
    public async Task Ship_order_with_requestId_success()
    {
        _mediatorMock.Send(Arg.Any<IdentifiedCommand<ShipOrderCommand, bool>>(), default)
            .Returns(Task.FromResult(true));

        var orderServices = new OrderServices(_mediatorMock, _orderQueriesMock, _identityServiceMock, _loggerMock);
        var result = await OrdersApi.ShipOrderAsync(Guid.NewGuid(), new ShipOrderCommand(1), orderServices);

        Assert.IsInstanceOfType<Ok>(result.Result);
    }

    [TestMethod]
    public async Task Ship_order_bad_request()
    {
        _mediatorMock.Send(Arg.Any<IdentifiedCommand<CreateOrderCommand, CreateOrderResult>>(), default)
            .Returns(Task.FromResult(new CreateOrderResult(true)));

        var orderServices = new OrderServices(_mediatorMock, _orderQueriesMock, _identityServiceMock, _loggerMock);
        var result = await OrdersApi.ShipOrderAsync(Guid.Empty, new ShipOrderCommand(1), orderServices);

        Assert.IsInstanceOfType<BadRequest<string>>(result.Result);
    }

    [TestMethod]
    public async Task Get_orders_success()
    {
        var customerId = Guid.NewGuid();
        var fakeDynamicResult = Enumerable.Empty<OrderSummary>();

        _identityServiceMock.GetUserIdentity()
            .Returns(customerId.ToString());

        _orderQueriesMock.GetOrdersFromUserAsync(customerId)
            .Returns(Task.FromResult(fakeDynamicResult));

        var orderServices = new OrderServices(_mediatorMock, _orderQueriesMock, _identityServiceMock, _loggerMock);
        var result = await OrdersApi.GetOrdersByUserAsync(orderServices);

        Assert.IsInstanceOfType<Ok<IEnumerable<OrderSummary>>>(result);
    }

    [TestMethod]
    public async Task Get_order_success()
    {
        var customerId = Guid.NewGuid();
        var fakeOrderId = 123;
        var fakeDynamicResult = new Order();
        _identityServiceMock.GetUserIdentity()
            .Returns(customerId.ToString());
        _orderQueriesMock.GetOrderAsync(fakeOrderId, customerId)
            .Returns(Task.FromResult(fakeDynamicResult));

        var orderServices = new OrderServices(_mediatorMock, _orderQueriesMock, _identityServiceMock, _loggerMock);
        var result = await OrdersApi.GetOrderAsync(fakeOrderId, orderServices);

        Assert.IsInstanceOfType<Ok<Order>>(result.Result);
        Assert.AreSame(fakeDynamicResult, ((Ok<Order>)result.Result).Value);
    }

    [TestMethod]
    public async Task Get_order_fails()
    {
        var customerId = Guid.NewGuid();
        var fakeOrderId = 123;
        _identityServiceMock.GetUserIdentity()
            .Returns(customerId.ToString());
#pragma warning disable NS5003
        _orderQueriesMock.GetOrderAsync(fakeOrderId, customerId)
            .Throws(new KeyNotFoundException());
#pragma warning restore NS5003

        var orderServices = new OrderServices(_mediatorMock, _orderQueriesMock, _identityServiceMock, _loggerMock);
        var result = await OrdersApi.GetOrderAsync(fakeOrderId, orderServices);

        Assert.IsInstanceOfType<NotFound>(result.Result);
    }

    [TestMethod]
    public async Task Get_order_unauthorized()
    {
        var fakeOrderId = 123;
        _identityServiceMock.GetUserIdentity()
            .Returns(string.Empty);

        var orderServices = new OrderServices(_mediatorMock, _orderQueriesMock, _identityServiceMock, _loggerMock);
        var result = await OrdersApi.GetOrderAsync(fakeOrderId, orderServices);

        Assert.IsInstanceOfType<UnauthorizedHttpResult>(result.Result);
    }
}
