namespace eShop.Ordering.UnitTests.Application;

[TestClass]
public class IdentifiedCommandHandlerTest
{
    private readonly IRequestManager _requestManager;
    private readonly IMediator _mediator;
    private readonly ILogger<IdentifiedCommandHandler<CreateOrderCommand, CreateOrderResult>> _loggerMock;

    public IdentifiedCommandHandlerTest()
    {
        _requestManager = Substitute.For<IRequestManager>();
        _mediator = Substitute.For<IMediator>();
        _loggerMock = Substitute.For<ILogger<IdentifiedCommandHandler<CreateOrderCommand, CreateOrderResult>>>();
    }

    [TestMethod]
    public async Task Handler_sends_command_when_order_no_exists()
    {
        // Arrange
        var fakeGuid = Guid.NewGuid();
        var fakeOrderCmd = new IdentifiedCommand<CreateOrderCommand, CreateOrderResult>(FakeOrderRequest(), fakeGuid);

        _requestManager.TryCreateRequestForCommandAsync<CreateOrderCommand>(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));

        _mediator.Send(Arg.Any<IRequest<CreateOrderResult>>(), default)
            .Returns(Task.FromResult(new CreateOrderResult(true, 1, "ORD-TEST")));

        // Act
        var handler = new CreateOrderIdentifiedCommandHandler(_mediator, _requestManager, _loggerMock);
        var result = await handler.Handle(fakeOrderCmd, CancellationToken.None);

        // Assert
        Assert.IsTrue(result.Succeeded);
        await _mediator.Received().Send(Arg.Any<IRequest<CreateOrderResult>>(), default);
    }

    [TestMethod]
    public async Task Handler_sends_no_command_when_order_already_exists()
    {
        // Arrange
        var fakeGuid = Guid.NewGuid();
        var fakeOrderCmd = new IdentifiedCommand<CreateOrderCommand, CreateOrderResult>(FakeOrderRequest(), fakeGuid);

        _requestManager.TryCreateRequestForCommandAsync<CreateOrderCommand>(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(false));

        _mediator.Send(Arg.Any<IRequest<CreateOrderResult>>(), default)
            .Returns(Task.FromResult(new CreateOrderResult(true)));

        // Act
        var handler = new CreateOrderIdentifiedCommandHandler(_mediator, _requestManager, _loggerMock);
        var result = await handler.Handle(fakeOrderCmd, CancellationToken.None);

        // Assert
        Assert.IsTrue(result.Succeeded);
        await _mediator.DidNotReceive().Send(Arg.Any<IRequest<CreateOrderResult>>(), default);
    }

    private CreateOrderCommand FakeOrderRequest(Dictionary<string, object> args = null)
    {
        return new CreateOrderCommand(
            new List<OrderItemDTO>(),
            customerId: Guid.NewGuid(),
            receiverName: "Minh",
            receiverPhone: "0912345678",
            province: "Ha Noi",
            district: "Cau Giay",
            ward: "Dich Vong",
            streetAddress: "123 Xuan Thuy",
            postalCode: null,
            paymentMethod: eShop.Ordering.Domain.AggregatesModel.OrderAggregate.PaymentMethod.COD);
    }
}
