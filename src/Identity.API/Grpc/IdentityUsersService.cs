using eShop.Identity.API.Data;
using eShop.Identity.API.Models;
using Grpc.Core;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace eShop.Identity.API.Grpc;

public class IdentityUsersService(
    ApplicationDbContext dbContext,
    UserManager<ApplicationUser> userManager) : IdentityUsers.IdentityUsersBase
{
    public override async Task<GetUsersStatusByIdsResponse> GetUsersStatusByIds(
        GetUsersStatusByIdsRequest request,
        ServerCallContext context)
    {
        var ids = request.Ids
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct()
            .ToList();

        var response = new GetUsersStatusByIdsResponse();
        if (ids.Count == 0)
        {
            return response;
        }

        var users = await dbContext.Users
            .AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new
            {
                u.Id,
                u.Status,
                u.UserType
            })
            .ToListAsync(context.CancellationToken);

        foreach (var u in users)
        {
            response.Items.Add(new UserStatusItem
            {
                Id = u.Id,
                Status = u.Status ?? UserStatus.Active,
                UserType = u.UserType ?? UserTypes.Customer
            });
        }

        return response;
    }

    public override async Task<UpdateUserStatusResponse> UpdateUserStatus(
        UpdateUserStatusRequest request,
        ServerCallContext context)
    {
        var normalized = request.Status?.Trim().ToUpperInvariant();
        if (normalized is not (UserStatus.Active or UserStatus.Locked or UserStatus.Banned))
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument,
                "Status must be ACTIVE, LOCKED, or BANNED."));
        }

        var user = await userManager.FindByIdAsync(request.UserId);
        if (user is null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, $"User {request.UserId} not found."));
        }

        if (string.Equals(user.UserType, UserTypes.Admin, StringComparison.OrdinalIgnoreCase) &&
            normalized != UserStatus.Active)
        {
            throw new RpcException(new Status(
                StatusCode.FailedPrecondition,
                "Cannot lock or ban an ADMIN account."));
        }

        user.Status = normalized;
        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            var err = string.Join("; ", result.Errors.Select(e => e.Description));
            throw new RpcException(new Status(StatusCode.Internal, err));
        }

        if (normalized != UserStatus.Active)
        {
            await dbContext.RefreshTokens
                .Where(rt => rt.UserId == user.Id && rt.RevokedAt == null)
                .ExecuteUpdateAsync(
                    s => s.SetProperty(rt => rt.RevokedAt, DateTime.UtcNow),
                    context.CancellationToken);
        }

        return new UpdateUserStatusResponse
        {
            Success = true,
            Status = user.Status,
            Message = $"User status updated to {user.Status}."
        };
    }
}

