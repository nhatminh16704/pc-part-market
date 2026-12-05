using eShop.Identity.API.Data;
using eShop.BuildingBlocks.Web.Rbac;
using Microsoft.EntityFrameworkCore;

namespace eShop.Identity.API.Grpc;

public sealed class DbRbacRolePermissionSource(ApplicationDbContext dbContext) : IRbacRolePermissionSource
{
    public async Task<Dictionary<string, string[]>> LoadAllAsync(CancellationToken cancellationToken)
    {
        var roles = await dbContext.Roles
            .AsNoTracking()
            .Where(r => r.Name != null)
            .Select(r => new { r.Id, Name = r.Name! })
            .ToListAsync(cancellationToken);

        var claims = await dbContext.RoleClaims
            .AsNoTracking()
            .Where(rc => rc.ClaimType == "permission" && rc.ClaimValue != null)
            .Select(rc => new { rc.RoleId, Value = rc.ClaimValue! })
            .ToListAsync(cancellationToken);

        var claimsByRoleId = claims
            .GroupBy(c => c.RoleId)
            .ToDictionary(
                g => g.Key,
                g => g.Select(x => x.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());

        var result = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var role in roles)
        {
            result[role.Name] = claimsByRoleId.TryGetValue(role.Id, out var perms)
                ? perms
                : [];
        }

        return result;
    }
}

