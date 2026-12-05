using eShop.Customer.API.Infrastructure;
using eShop.BuildingBlocks.Web.Rbac;
using Microsoft.EntityFrameworkCore;

namespace eShop.Customer.API.Features.Customers;

public static class GetCustomerByIdEndpoint
{
    public static RouteHandlerBuilder MapGetCustomerById(this IEndpointRouteBuilder endpoints)
    {
        return endpoints.MapGet("/{id:guid}", Handle)
            .RequireAuthorization(Permissions.CustomersRead)
            .WithName("GetCustomerById")
            .WithSummary("Get customer by ID (Staff/Admin)")
            .WithDescription("Retrieves a specific customer's profile by their ID. Requires Staff or Admin role.")
            .Produces<CustomerProfileDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    public static async Task<IResult> Handle(
        Guid id,
        CustomerContext db,
        eShop.Identity.API.Grpc.IdentityUsers.IdentityUsersClient identityClient,
        CancellationToken ct)
    {
        var customer = await db.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (customer is null)
        {
            return Results.Problem("Không tìm thấy khách hàng.", statusCode: StatusCodes.Status404NotFound);
        }

        var status = "ACTIVE";
        var userType = "CUSTOMER";
        try
        {
            var grpcReq = new eShop.Identity.API.Grpc.GetUsersStatusByIdsRequest();
            grpcReq.Ids.Add(customer.Id.ToString());
            var grpcRes = await identityClient.GetUsersStatusByIdsAsync(
                grpcReq,
                deadline: DateTime.UtcNow.AddSeconds(5),
                cancellationToken: ct);
            var item = grpcRes.Items.FirstOrDefault();
            if (item is not null)
            {
                status = item.Status;
                userType = item.UserType;
            }
        }
        catch
        {
            // Fallback gracefully if Identity.API gRPC is temporarily unavailable
        }

        return Results.Ok(CustomerProfileDto.FromEntity(customer, status, userType));
    }
}
