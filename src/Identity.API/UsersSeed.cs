using System.Security.Claims;
using eShop.BuildingBlocks.Web.Rbac;

namespace eShop.Identity.API;

public class UsersSeed(
    ILogger<UsersSeed> logger,
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    RbacCacheService rbacCache) : IDbSeeder<ApplicationDbContext>
{
    public async Task SeedAsync(ApplicationDbContext context)
    {
        await EnsureRoleAsync("Admin", Permissions.AdminDefaults);
        await EnsureRoleAsync("Staff", Permissions.StaffDefaults);
        await EnsureRoleAsync("Customer", []);

        var alice = await userManager.FindByNameAsync("alice");

        if (alice == null)
        {
            alice = new ApplicationUser
            {
                Id = Guid.NewGuid().ToString(),
                UserName = "alice",
                Email = "AliceSmith@email.com",
                EmailConfirmed = true,
                PhoneNumber = "1234567890",
                Status = UserStatus.Active,
                UserType = UserTypes.Admin
            };

            var result = await userManager.CreateAsync(alice, "Pass123$");

            if (!result.Succeeded)
            {
                throw new Exception(result.Errors.First().Description);
            }

            if (logger.IsEnabled(LogLevel.Debug))
            {
                logger.LogDebug("alice created");
            }
        }

        if (!await userManager.IsInRoleAsync(alice, "Admin"))
        {
            await userManager.AddToRoleAsync(alice, "Admin");
        }

        var bob = await userManager.FindByNameAsync("bob");

        if (bob == null)
        {
            bob = new ApplicationUser
            {
                Id = Guid.NewGuid().ToString(),
                UserName = "bob",
                Email = "BobSmith@email.com",
                EmailConfirmed = true,
                PhoneNumber = "1234567890",
                Status = UserStatus.Active,
                UserType = UserTypes.Customer
            };

            var result = await userManager.CreateAsync(bob, "Pass123$");

            if (!result.Succeeded)
            {
                throw new Exception(result.Errors.First().Description);
            }

            if (logger.IsEnabled(LogLevel.Debug))
            {
                logger.LogDebug("bob created");
            }
        }

        if (!await userManager.IsInRoleAsync(bob, "Customer"))
        {
            await userManager.AddToRoleAsync(bob, "Customer");
        }

        await rbacCache.InvalidateAsync();
    }

    private async Task EnsureRoleAsync(string roleName, IReadOnlyList<string> defaultPermissions)
    {
        var role = await roleManager.FindByNameAsync(roleName);
        if (role is null)
        {
            role = new IdentityRole(roleName);
            var createRes = await roleManager.CreateAsync(role);
            if (!createRes.Succeeded)
            {
                throw new Exception(createRes.Errors.First().Description);
            }
        }

        var existingClaims = await roleManager.GetClaimsAsync(role);
        var existingPerms = existingClaims
            .Where(c => c.Type == "permission")
            .Select(c => c.Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (existingPerms.Count == 0 && defaultPermissions.Count > 0)
        {
            foreach (var perm in defaultPermissions)
            {
                await roleManager.AddClaimAsync(role, new Claim("permission", perm));
            }
        }
    }
}
