using System.Security.Claims;
using System.Text.Json;
using eShop.Contracts;
using eShop.Payment.API.Infrastructure;
using eShop.Payment.API.Model;
using eShop.Payment.API.Options;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace eShop.Payment.API.Features.Payments;

public static class PaymentEndpoints
{
    public static RouteGroupBuilder MapPaymentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/payments");

        group.MapPost("/stripe/checkout-session", CreateStripeCheckoutSessionAsync)
            .RequireAuthorization()
            .WithName("CreateStripeCheckoutSession");

        group.MapGet("/orders/{orderId:int}", GetOrderPaymentStatusAsync)
            .RequireAuthorization()
            .WithName("GetOrderPaymentStatus");

        group.MapPost("/webhook/stripe", HandleStripeWebhookAsync)
            .AllowAnonymous()
            .WithName("HandleStripeWebhook");

        return group;
    }

    private static async Task<IResult> CreateStripeCheckoutSessionAsync(
        CreateCheckoutSessionRequest request,
        ClaimsPrincipal user,
        PaymentContext db,
        IOptions<StripeOptions> stripeOptions,
        CancellationToken ct)
    {
        if (!TryGetCustomerId(user, out var customerId))
        {
            return Results.Unauthorized();
        }

        var opts = stripeOptions.Value;
        if (string.IsNullOrWhiteSpace(opts.SecretKey))
        {
            return Results.Problem(
                title: "Stripe is not configured.",
                detail: "Stripe:SecretKey is missing.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        var now = DateTime.UtcNow;
        var strategy = db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync<IResult>(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var payment = await db.Payments
                .FromSqlInterpolated(
                    $"""
                    SELECT * FROM payment.payments
                    WHERE "OrderId" = {request.OrderId} AND "CustomerId" = {customerId}
                    ORDER BY "CreatedAt" DESC
                    LIMIT 1
                    FOR UPDATE
                    """)
                .FirstOrDefaultAsync(ct);

            if (payment is null)
            {
                return Results.NotFound("Payment record not found for this order.");
            }

            if (payment.Status == PaymentRecordStatus.Succeeded)
            {
                return Results.BadRequest("Order is already paid.");
            }

            if (payment.Status is PaymentRecordStatus.Expired or PaymentRecordStatus.Failed or PaymentRecordStatus.Refunded
                || (payment.ExpiresAt.HasValue && payment.ExpiresAt.Value <= now))
            {
                return Results.BadRequest("Payment window has expired.");
            }

            if (payment.Status == PaymentRecordStatus.Pending && !string.IsNullOrWhiteSpace(payment.CheckoutUrl))
            {
                await tx.CommitAsync(ct);
                return Results.Ok(new CheckoutSessionResponse(payment.CheckoutUrl, payment.ExpiresAt));
            }

            var lineItems = BuildStripeLineItems(payment);

            var orderIdText = payment.OrderId.ToString();
            var sessionOptions = new SessionCreateOptions
            {
                Mode = "payment",
                Locale = "en",
                SuccessUrl = opts.SuccessUrl.Replace("{ORDER_ID}", orderIdText),
                CancelUrl = opts.CancelUrl.Replace("{ORDER_ID}", orderIdText),
                ExpiresAt = now.AddMinutes(30),
                Metadata = new Dictionary<string, string>
                {
                    ["orderId"] = orderIdText,
                    ["orderNumber"] = payment.OrderNumber
                },
                LineItems = lineItems
            };

            var client = new StripeClient(opts.SecretKey);
            var sessionService = new SessionService(client);
            var requestOptions = new RequestOptions
            {
                IdempotencyKey = $"checkout_order_{payment.OrderId}_{payment.Id}"
            };
            var session = await sessionService.CreateAsync(sessionOptions, requestOptions, ct);

            payment.CheckoutSessionId = session.Id;
            payment.CheckoutUrl = session.Url;
            payment.Status = PaymentRecordStatus.Pending;
            payment.UpdatedAt = now;

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return Results.Ok(new CheckoutSessionResponse(session.Url, payment.ExpiresAt));
        });
    }

    private static async Task<IResult> GetOrderPaymentStatusAsync(
        int orderId,
        ClaimsPrincipal user,
        PaymentContext db,
        CancellationToken ct)
    {
        if (!TryGetCustomerId(user, out var customerId))
        {
            return Results.Unauthorized();
        }

        var payment = await db.Payments
            .AsNoTracking()
            .Where(p => p.OrderId == orderId && p.CustomerId == customerId)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new OrderPaymentStatusResponse(
                p.OrderId,
                p.OrderNumber,
                p.Status,
                p.Amount,
                p.Currency,
                p.CheckoutUrl,
                p.ExpiresAt,
                p.PaidAt))
            .FirstOrDefaultAsync(ct);

        return payment is null ? Results.NotFound() : Results.Ok(payment);
    }

    private static async Task<IResult> HandleStripeWebhookAsync(
        HttpContext httpContext,
        PaymentContext db,
        IPublishEndpoint publishEndpoint,
        IOptions<StripeOptions> stripeOptions,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("StripeWebhook");
        var opts = stripeOptions.Value;

        if (string.IsNullOrWhiteSpace(opts.WebhookSecret))
        {
            return Results.Problem(
                title: "Stripe webhook secret is not configured.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        using var reader = new StreamReader(httpContext.Request.Body);
        var rawBody = await reader.ReadToEndAsync(ct);
        var signatureHeader = httpContext.Request.Headers["Stripe-Signature"].ToString();

        Stripe.Event stripeEvent;
        try
        {
            stripeEvent = EventUtility.ConstructEvent(
                rawBody,
                signatureHeader,
                opts.WebhookSecret,
                throwOnApiVersionMismatch: false);
        }
        catch (StripeException ex)
        {
            logger.LogWarning(ex, "Invalid Stripe webhook signature: {Message}", ex.Message);
            return Results.BadRequest("Invalid Stripe signature.");
        }

        var now = DateTime.UtcNow;
        var strategy = db.Database.CreateExecutionStrategy();

        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var inserted = await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO payment.webhook_events ("Id", "Provider", "ProviderEventId", "EventType", "Payload", "ProcessedAt")
                VALUES ({Guid.NewGuid()}, {PaymentProviders.Stripe}, {stripeEvent.Id}, {stripeEvent.Type}, {rawBody}::jsonb, {now})
                ON CONFLICT ("Provider", "ProviderEventId") DO NOTHING
                """,
                ct);

            if (inserted == 0)
            {
                await tx.CommitAsync(ct);
                return;
            }

            switch (stripeEvent.Type)
            {
                case EventTypes.CheckoutSessionCompleted:
                {
                    if (stripeEvent.Data.Object is Session session)
                    {
                        var payment = await FindPaymentBySessionAsync(db, session, ct);
                        if (payment is not null && payment.Status != PaymentRecordStatus.Succeeded)
                        {
                            payment.Status = PaymentRecordStatus.Succeeded;
                            payment.PaymentIntentId = session.PaymentIntentId;
                            payment.PaidAt = now;
                            payment.UpdatedAt = now;

                            await publishEndpoint.Publish(new OrderPaymentSucceededEvent(payment.OrderId), ct);
                        }
                    }
                    break;
                }
                case EventTypes.CheckoutSessionExpired:
                {
                    if (stripeEvent.Data.Object is Session session)
                    {
                        var payment = await FindPaymentBySessionAsync(db, session, ct);
                        if (payment is not null && payment.Status is PaymentRecordStatus.AwaitingPayment or PaymentRecordStatus.Pending)
                        {
                            payment.Status = PaymentRecordStatus.Expired;
                            payment.FailureReason = "Stripe checkout session expired.";
                            payment.UpdatedAt = now;
                        }
                    }
                    break;
                }
                case EventTypes.PaymentIntentPaymentFailed:
                {
                    if (stripeEvent.Data.Object is PaymentIntent intent)
                    {
                        var payment = await db.Payments
                            .FirstOrDefaultAsync(p => p.PaymentIntentId == intent.Id, ct);

                        if (payment is not null && payment.Status is PaymentRecordStatus.AwaitingPayment or PaymentRecordStatus.Pending)
                        {
                            payment.FailureReason = intent.LastPaymentError?.Message ?? "Payment failed.";
                            payment.UpdatedAt = now;
                        }
                    }
                    break;
                }
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });

        return Results.Ok();
    }

    private static async Task<Model.PaymentRecord?> FindPaymentBySessionAsync(
        PaymentContext db,
        Session session,
        CancellationToken ct)
    {
        var payment = await db.Payments
            .FirstOrDefaultAsync(p => p.CheckoutSessionId == session.Id, ct);

        if (payment is not null)
        {
            return payment;
        }

        if (session.Metadata is not null &&
            session.Metadata.TryGetValue("orderId", out var orderIdRaw) &&
            int.TryParse(orderIdRaw, out var orderId))
        {
            return await db.Payments
                .Where(p => p.OrderId == orderId)
                .OrderByDescending(p => p.CreatedAt)
                .FirstOrDefaultAsync(ct);
        }

        return null;
    }

    private static List<SessionLineItemOptions> BuildStripeLineItems(Model.PaymentRecord payment)
    {
        if (!string.IsNullOrWhiteSpace(payment.ItemsJson))
        {
            var items = JsonSerializer.Deserialize<List<PaymentLineItem>>(payment.ItemsJson);
            if (items is { Count: > 0 } && items.Sum(i => i.UnitAmount * i.Quantity) == payment.Amount)
            {
                return items.Select(item =>
                {
                    var productData = new SessionLineItemPriceDataProductDataOptions
                    {
                        Name = item.ProductName
                    };

                    if (Uri.TryCreate(item.ImageUrl, UriKind.Absolute, out var imageUri) &&
                        imageUri.Scheme == Uri.UriSchemeHttps)
                    {
                        productData.Images = [imageUri.ToString()];
                    }

                    return new SessionLineItemOptions
                    {
                        Quantity = item.Quantity,
                        PriceData = new SessionLineItemPriceDataOptions
                        {
                            Currency = payment.Currency,
                            UnitAmount = item.UnitAmount,
                            ProductData = productData
                        }
                    };
                }).ToList();
            }
        }

        return
        [
            new SessionLineItemOptions
            {
                Quantity = 1,
                PriceData = new SessionLineItemPriceDataOptions
                {
                    Currency = payment.Currency,
                    UnitAmount = payment.Amount,
                    ProductData = new SessionLineItemPriceDataProductDataOptions
                    {
                        Name = string.IsNullOrWhiteSpace(payment.OrderNumber)
                            ? $"Order #{payment.OrderId}"
                            : $"Order {payment.OrderNumber}"
                    }
                }
            }
        ];
    }

    private static bool TryGetCustomerId(ClaimsPrincipal user, out Guid customerId)
    {
        var sub = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
        return Guid.TryParse(sub, out customerId) && customerId != Guid.Empty;
    }
}

public record CreateCheckoutSessionRequest(int OrderId);

public record CheckoutSessionResponse(string CheckoutUrl, DateTime? ExpiresAt);

public record OrderPaymentStatusResponse(
    int OrderId,
    string OrderNumber,
    string Status,
    long Amount,
    string Currency,
    string? CheckoutUrl,
    DateTime? ExpiresAt,
    DateTime? PaidAt);
