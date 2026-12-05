using eShop.Identity.API.Grpc;
using eShop.BuildingBlocks.Web.Rbac;
using Grpc.Core;

namespace eShop.Customer.API.Features.Customers;

public record UpdateCustomerStatusRequest(string Status);

public record UpdateCustomerStatusResponse(Guid Id, string Status, string Message);

public static class UpdateCustomerStatusEndpoint
{
    public static RouteHandlerBuilder MapUpdateCustomerStatus(this IEndpointRouteBuilder endpoints)
    {
        return endpoints.MapPut("/{id:guid}/status", Handle)
            .RequireAuthorization(Permissions.CustomersLock)
            .WithName("UpdateCustomerStatus")
            .WithSummary("Update user account status (Staff/Admin)")
            .WithDescription("Locks, bans, or reactivates a customer account via Identity.API gRPC.")
            .Produces<UpdateCustomerStatusResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
    }

    public static async Task<IResult> Handle(
        Guid id,
        UpdateCustomerStatusRequest request,
        IdentityUsers.IdentityUsersClient identityClient,
        CancellationToken ct)
    {
        try
        {
            var res = await identityClient.UpdateUserStatusAsync(
                new UpdateUserStatusRequest
                {
                    UserId = id.ToString(),
                    Status = request.Status ?? string.Empty
                },
                deadline: DateTime.UtcNow.AddSeconds(5),
                cancellationToken: ct);

            return Results.Ok(new UpdateCustomerStatusResponse(id, res.Status, res.Message));
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return Results.NotFound(new { detail = ex.Status.Detail });
        }
        catch (RpcException ex) when (ex.StatusCode is StatusCode.InvalidArgument or StatusCode.FailedPrecondition)
        {
            return Results.BadRequest(new { detail = ex.Status.Detail });
        }
    }
}

