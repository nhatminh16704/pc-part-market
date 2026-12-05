using eShop.BuildingBlocks.Web.Rbac;
using eShop.BuildingBlocks.Web.Rbac.Grpc;
using Grpc.Core;

namespace eShop.Identity.API.Grpc;

public sealed class RbacGrpcService(RbacCacheService rbacCache) : Rbac.RbacBase
{
    public override async Task<GetAllRolePermissionsResponse> GetAllRolePermissions(
        GetAllRolePermissionsRequest request,
        ServerCallContext context)
    {
        var map = await rbacCache.GetRolePermissionsAsync(context.CancellationToken);
        var response = new GetAllRolePermissionsResponse();

        foreach (var (roleName, perms) in map)
        {
            var entry = new RolePermissionEntry { RoleName = roleName };
            entry.Permissions.AddRange(perms);
            response.Roles.Add(entry);
        }

        return response;
    }
}

