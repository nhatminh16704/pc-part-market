using System.Security.Claims;
using eShop.Basket.API.Features.Basket;
using eShop.Basket.API.Model;
using eShop.Basket.API.Repositories;
using eShop.Basket.API.Services;
using Microsoft.AspNetCore.Http.HttpResults;

namespace eShop.Basket.UnitTests;

[TestClass]
public class BasketEndpointsTests
{
    [TestMethod]
    public async Task GetBasket_UsesAuthenticatedSub_IgnoresXBuyerIdHeader()
    {
        var userId = Guid.NewGuid().ToString();
        var spoofedHeader = Guid.NewGuid().ToString();
        var repo = Substitute.For<IBasketRepository>();
        var catalog = Substitute.For<ICatalogApiClient>();
        repo.GetBasketAsync(userId).Returns(Task.FromResult<CustomerBasket>(new CustomerBasket(userId)));

        var httpContext = new DefaultHttpContext();
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", userId)], "Bearer"));
        httpContext.Request.Headers["X-Buyer-Id"] = spoofedHeader;

        var result = await BasketEndpoints.GetBasketAsync(httpContext, repo, catalog, CancellationToken.None);

        Assert.IsInstanceOfType<Ok<BasketResponse>>(result);
        await repo.Received(1).GetBasketAsync(userId);
        await repo.DidNotReceive().GetBasketAsync(spoofedHeader);
    }

    [TestMethod]
    public async Task GetBasket_AnonymousValidGuidHeader_IsolatesUnderGuestNamespace()
    {
        var targetUserGuid = Guid.NewGuid();
        var expectedGuestKey = $"guest:{targetUserGuid:D}";
        var repo = Substitute.For<IBasketRepository>();
        var catalog = Substitute.For<ICatalogApiClient>();
        repo.GetBasketAsync(expectedGuestKey).Returns(Task.FromResult<CustomerBasket>(new CustomerBasket(expectedGuestKey)));

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers["X-Buyer-Id"] = targetUserGuid.ToString();

        var result = await BasketEndpoints.GetBasketAsync(httpContext, repo, catalog, CancellationToken.None);

        Assert.IsInstanceOfType<Ok<BasketResponse>>(result);
        await repo.Received(1).GetBasketAsync(expectedGuestKey);
        await repo.DidNotReceive().GetBasketAsync(targetUserGuid.ToString());
    }

    [TestMethod]
    public async Task GetBasket_AnonymousQueryBuyerIdOnly_ReturnsBadRequest()
    {
        var repo = Substitute.For<IBasketRepository>();
        var catalog = Substitute.For<ICatalogApiClient>();

        var httpContext = new DefaultHttpContext();
        httpContext.Request.QueryString = new QueryString($"?buyerId={Guid.NewGuid()}");

        var result = await BasketEndpoints.GetBasketAsync(httpContext, repo, catalog, CancellationToken.None);

        Assert.IsInstanceOfType<IStatusCodeHttpResult>(result);
        Assert.AreEqual(StatusCodes.Status400BadRequest, ((IStatusCodeHttpResult)result).StatusCode);
        await repo.DidNotReceive().GetBasketAsync(Arg.Any<string>());
    }

    [TestMethod]
    public async Task GetBasket_AnonymousMissingOrInvalidHeader_ReturnsBadRequest()
    {
        var repo = Substitute.For<IBasketRepository>();
        var catalog = Substitute.For<ICatalogApiClient>();

        var emptyContext = new DefaultHttpContext();
        var emptyResult = await BasketEndpoints.GetBasketAsync(emptyContext, repo, catalog, CancellationToken.None);
        Assert.AreEqual(StatusCodes.Status400BadRequest, ((IStatusCodeHttpResult)emptyResult).StatusCode);

        var invalidContext = new DefaultHttpContext();
        invalidContext.Request.Headers["X-Buyer-Id"] = "not-a-guid";
        var invalidResult = await BasketEndpoints.GetBasketAsync(invalidContext, repo, catalog, CancellationToken.None);
        Assert.AreEqual(StatusCodes.Status400BadRequest, ((IStatusCodeHttpResult)invalidResult).StatusCode);

        await repo.DidNotReceive().GetBasketAsync(Arg.Any<string>());
    }
}

