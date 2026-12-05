using eShop.Customer.API.Extensions;
using eShop.Customer.API.Infrastructure;
using eShop.BuildingBlocks.Web.Rbac;
using Microsoft.EntityFrameworkCore;

namespace eShop.Customer.API.Features.Customers;

public record CustomerListResponse(
    int PageIndex,
    int PageSize,
    long Count,
    IReadOnlyList<CustomerProfileDto> Data
);

public static class GetCustomersEndpoint
{
    public static RouteHandlerBuilder MapGetCustomers(this IEndpointRouteBuilder endpoints)
    {
        return endpoints.MapGet("/", Handle)
            .RequireAuthorization(Permissions.CustomersRead)
            .WithName("GetCustomers")
            .WithSummary("List customers (Staff/Admin)")
            .WithDescription("Returns a paginated list of customers with optional search by email, name, or phone.")
            .Produces<CustomerListResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
    }

    public static async Task<IResult> Handle(
        CustomerContext db,
        eShop.Identity.API.Grpc.IdentityUsers.IdentityUsersClient identityClient,
        string? q = null,
        int pageIndex = 0,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        pageIndex = Math.Max(0, pageIndex);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.Customers.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = $"%{q.Trim()}%";
            query = query.Where(c =>
                EF.Functions.ILike(c.Email, term) ||
                (c.FirstName != null && EF.Functions.ILike(c.FirstName, term)) ||
                (c.LastName != null && EF.Functions.ILike(c.LastName, term)) ||
                (c.PhoneNumber != null && EF.Functions.ILike(c.PhoneNumber, term)));
        }

        var totalCount = await query.LongCountAsync(ct);

        var entities = await query
            .OrderByDescending(c => c.CreatedAt)
            .Skip(pageIndex * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var statusByUserId = new Dictionary<string, eShop.Identity.API.Grpc.UserStatusItem>();
        if (entities.Count > 0)
        {
            try
            {
                var grpcReq = new eShop.Identity.API.Grpc.GetUsersStatusByIdsRequest();
                grpcReq.Ids.AddRange(entities.Select(c => c.Id.ToString()));

                var grpcRes = await identityClient.GetUsersStatusByIdsAsync(
                    grpcReq,
                    deadline: DateTime.UtcNow.AddSeconds(5),
                    cancellationToken: ct);

                foreach (var item in grpcRes.Items)
                {
                    statusByUserId[item.Id] = item;
                }
            }
            catch
            {
                // Fallback gracefully if Identity.API gRPC is temporarily unavailable
            }
        }

        var items = entities
            .Select(c =>
            {
                statusByUserId.TryGetValue(c.Id.ToString(), out var info);
                return CustomerProfileDto.FromEntity(
                    c,
                    info?.Status ?? "ACTIVE",
                    info?.UserType ?? "CUSTOMER");
            })
            .ToList();

        return Results.Ok(new CustomerListResponse(pageIndex, pageSize, totalCount, items));
    }
}
