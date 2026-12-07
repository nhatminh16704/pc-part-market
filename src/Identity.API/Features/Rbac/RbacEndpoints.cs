#nullable enable

using System.Security.Claims;
using eShop.Identity.API.Data;
using eShop.Identity.API.Models;
using eShop.BuildingBlocks.Web.Rbac;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace eShop.Identity.API.Features.Rbac;

public record RoleDto(
    string Id,
    string Name,
    bool IsSystem,
    int UserCount,
    IReadOnlyList<string> Permissions);

public record SaveRoleRequest(string Name, IReadOnlyList<string> Permissions);

public record StaffUserDto(
    string Id,
    string UserName,
    string Email,
    string? PhoneNumber,
    string Status,
    string UserType,
    IReadOnlyList<string> Roles);

public record CreateStaffRequest(
    string UserName,
    string Email,
    string Password,
    string? PhoneNumber,
    string Role);

public record UpdateStaffRequest(
    string UserName,
    string Email,
    string? PhoneNumber,
    string Role,
    string? NewPassword = null,
    string? Status = null);

public record UpdateStaffRoleRequest(string Role);

public record UpdateStaffStatusRequest(string Status);

public static class RbacEndpoints
{
    private static readonly HashSet<string> SystemRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "Admin",
        "Staff",
        "Customer"
    };

    public static IEndpointRouteBuilder MapRbacEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/admin/rbac")
            .RequireAuthorization(Permissions.RbacManage)
            .WithTags("RBAC");

        group.MapGet("/permissions", GetPermissions);
        group.MapGet("/roles", GetRoles);
        group.MapPost("/roles", CreateRole);
        group.MapPut("/roles/{roleId}", UpdateRole);
        group.MapDelete("/roles/{roleId}", DeleteRole);

        group.MapGet("/staff", GetStaff);
        group.MapPost("/staff", CreateStaff);
        group.MapPut("/staff/{userId}", UpdateStaff);
        group.MapPut("/staff/{userId}/role", UpdateStaffRole);
        group.MapPut("/staff/{userId}/status", UpdateStaffStatus);

        return app;
    }

    private static IResult GetPermissions() => Results.Ok(Permissions.All);

    private static async Task<IResult> GetRoles(
        ApplicationDbContext db,
        CancellationToken ct)
    {
        var roles = await db.Roles
            .AsNoTracking()
            .Where(r => r.Name != null)
            .OrderBy(r => r.Name)
            .Select(r => new { r.Id, Name = r.Name! })
            .ToListAsync(ct);

        var claims = await db.RoleClaims
            .AsNoTracking()
            .Where(rc => rc.ClaimType == "permission" && rc.ClaimValue != null)
            .Select(rc => new { rc.RoleId, Value = rc.ClaimValue! })
            .ToListAsync(ct);

        var userCounts = await db.UserRoles
            .AsNoTracking()
            .GroupBy(ur => ur.RoleId)
            .Select(g => new { RoleId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RoleId, x => x.Count, ct);

        var claimsByRole = claims
            .GroupBy(c => c.RoleId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.Value).Distinct().ToList());

        var result = roles.Select(r => new RoleDto(
            r.Id,
            r.Name,
            SystemRoles.Contains(r.Name),
            userCounts.GetValueOrDefault(r.Id, 0),
            string.Equals(r.Name, "Admin", StringComparison.OrdinalIgnoreCase)
                ? Permissions.AdminDefaults
                : claimsByRole.GetValueOrDefault(r.Id, [])));

        return Results.Ok(result);
    }

    private static async Task<IResult> CreateRole(
        SaveRoleRequest request,
        RoleManager<IdentityRole> roleManager,
        RbacCacheService rbacCache,
        CancellationToken ct)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return Results.BadRequest(new { detail = "Tên vai trò không được để trống." });
        }

        if (await roleManager.RoleExistsAsync(name))
        {
            return Results.BadRequest(new { detail = $"Vai trò '{name}' đã tồn tại." });
        }

        var role = new IdentityRole(name);
        var res = await roleManager.CreateAsync(role);
        if (!res.Succeeded)
        {
            return Results.BadRequest(new { detail = res.Errors.First().Description });
        }

        var validPerms = (request.Permissions ?? [])
            .Where(Permissions.IsKnown)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var perm in validPerms)
        {
            await roleManager.AddClaimAsync(role, new Claim("permission", perm));
        }

        await rbacCache.InvalidateAsync(ct);

        return Results.Created($"/api/v1/admin/rbac/roles/{role.Id}", new RoleDto(
            role.Id,
            role.Name!,
            false,
            0,
            validPerms));
    }

    private static async Task<IResult> UpdateRole(
        string roleId,
        SaveRoleRequest request,
        RoleManager<IdentityRole> roleManager,
        RbacCacheService rbacCache,
        CancellationToken ct)
    {
        var role = await roleManager.FindByIdAsync(roleId);
        if (role is null)
        {
            return Results.NotFound(new { detail = "Không tìm thấy vai trò." });
        }

        if (string.Equals(role.Name, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return Results.BadRequest(new { detail = "Không thể chỉnh sửa quyền của vai trò Admin gốc." });
        }

        var newName = request.Name?.Trim();
        if (!SystemRoles.Contains(role.Name!) && !string.IsNullOrWhiteSpace(newName) &&
            !string.Equals(role.Name, newName, StringComparison.OrdinalIgnoreCase))
        {
            role.Name = newName;
            var renameRes = await roleManager.UpdateAsync(role);
            if (!renameRes.Succeeded)
            {
                return Results.BadRequest(new { detail = renameRes.Errors.First().Description });
            }
        }

        var existingClaims = await roleManager.GetClaimsAsync(role);
        foreach (var claim in existingClaims.Where(c => c.Type == "permission"))
        {
            await roleManager.RemoveClaimAsync(role, claim);
        }

        var validPerms = (request.Permissions ?? [])
            .Where(Permissions.IsKnown)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var perm in validPerms)
        {
            await roleManager.AddClaimAsync(role, new Claim("permission", perm));
        }

        await rbacCache.InvalidateAsync(ct);

        return Results.Ok(new RoleDto(
            role.Id,
            role.Name!,
            SystemRoles.Contains(role.Name!),
            0,
            validPerms));
    }

    private static async Task<IResult> DeleteRole(
        string roleId,
        ApplicationDbContext db,
        RoleManager<IdentityRole> roleManager,
        RbacCacheService rbacCache,
        CancellationToken ct)
    {
        var role = await roleManager.FindByIdAsync(roleId);
        if (role is null)
        {
            return Results.NotFound(new { detail = "Không tìm thấy vai trò." });
        }

        if (SystemRoles.Contains(role.Name!))
        {
            return Results.BadRequest(new { detail = "Không thể xóa vai trò mặc định của hệ thống." });
        }

        var hasUsers = await db.UserRoles.AnyAsync(ur => ur.RoleId == role.Id, ct);
        if (hasUsers)
        {
            return Results.BadRequest(new { detail = "Vai trò đang có nhân viên sử dụng, hãy chuyển vai trò trước khi xóa." });
        }

        var res = await roleManager.DeleteAsync(role);
        if (!res.Succeeded)
        {
            return Results.BadRequest(new { detail = res.Errors.First().Description });
        }

        await rbacCache.InvalidateAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> GetStaff(
        ApplicationDbContext db,
        CancellationToken ct)
    {
        var users = await db.Users
            .AsNoTracking()
            .Where(u => u.UserType == UserTypes.Staff || u.UserType == UserTypes.Admin)
            .OrderBy(u => u.UserName)
            .Select(u => new
            {
                u.Id,
                UserName = u.UserName ?? "",
                Email = u.Email ?? "",
                u.PhoneNumber,
                u.Status,
                u.UserType
            })
            .ToListAsync(ct);

        var userIds = users.Select(u => u.Id).ToList();
        var userRoles = await (
            from ur in db.UserRoles.AsNoTracking()
            join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where userIds.Contains(ur.UserId) && r.Name != null
            select new { ur.UserId, RoleName = r.Name! }
        ).ToListAsync(ct);

        var rolesByUser = userRoles
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.RoleName).ToList());

        var result = users.Select(u => new StaffUserDto(
            u.Id,
            u.UserName,
            u.Email,
            u.PhoneNumber,
            u.Status ?? UserStatus.Active,
            u.UserType ?? UserTypes.Staff,
            rolesByUser.GetValueOrDefault(u.Id, [])));

        return Results.Ok(result);
    }

    private static async Task<IResult> CreateStaff(
        CreateStaffRequest request,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager)
    {
        var roleName = request.Role?.Trim();
        if (string.IsNullOrWhiteSpace(roleName) || !await roleManager.RoleExistsAsync(roleName))
        {
            return Results.BadRequest(new { detail = "Vai trò không hợp lệ." });
        }

        if (string.Equals(roleName, "Customer", StringComparison.OrdinalIgnoreCase))
        {
            return Results.BadRequest(new { detail = "Không thể gán vai trò Customer cho nhân viên." });
        }

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            UserName = request.UserName.Trim(),
            Email = request.Email.Trim(),
            EmailConfirmed = true,
            PhoneNumber = request.PhoneNumber?.Trim(),
            Status = UserStatus.Active,
            UserType = string.Equals(roleName, "Admin", StringComparison.OrdinalIgnoreCase)
                ? UserTypes.Admin
                : UserTypes.Staff
        };

        var createRes = await userManager.CreateAsync(user, request.Password);
        if (!createRes.Succeeded)
        {
            return Results.BadRequest(new { detail = createRes.Errors.First().Description });
        }

        await userManager.AddToRoleAsync(user, roleName);

        return Results.Created($"/api/v1/admin/rbac/staff/{user.Id}", new StaffUserDto(
            user.Id,
            user.UserName!,
            user.Email!,
            user.PhoneNumber,
            user.Status,
            user.UserType,
            [roleName]));
    }

    private static async Task<IResult> UpdateStaff(
        string userId,
        UpdateStaffRequest request,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        ApplicationDbContext db,
        CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return Results.NotFound(new { detail = "Không tìm thấy nhân viên." });
        }

        var isDefaultAdmin = string.Equals(user.UserName, "alice", StringComparison.OrdinalIgnoreCase);
        var roleName = request.Role?.Trim();
        if (string.IsNullOrWhiteSpace(roleName) || !await roleManager.RoleExistsAsync(roleName))
        {
            return Results.BadRequest(new { detail = "Vai trò không hợp lệ." });
        }

        if (string.Equals(roleName, "Customer", StringComparison.OrdinalIgnoreCase))
        {
            return Results.BadRequest(new { detail = "Không thể gán vai trò Customer cho nhân viên." });
        }

        if (isDefaultAdmin && !string.Equals(roleName, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            return Results.BadRequest(new { detail = "Không thể thay đổi vai trò tài khoản Admin mặc định." });
        }

        var newUserName = request.UserName?.Trim();
        var newEmail = request.Email?.Trim();
        if (string.IsNullOrWhiteSpace(newUserName) || string.IsNullOrWhiteSpace(newEmail))
        {
            return Results.BadRequest(new { detail = "Tên đăng nhập và Email không được để trống." });
        }

        if (!isDefaultAdmin && !string.Equals(user.UserName, newUserName, StringComparison.Ordinal))
        {
            var setNameRes = await userManager.SetUserNameAsync(user, newUserName);
            if (!setNameRes.Succeeded)
            {
                return Results.BadRequest(new { detail = setNameRes.Errors.First().Description });
            }
        }

        if (!string.Equals(user.Email, newEmail, StringComparison.OrdinalIgnoreCase))
        {
            var setEmailRes = await userManager.SetEmailAsync(user, newEmail);
            if (!setEmailRes.Succeeded)
            {
                return Results.BadRequest(new { detail = setEmailRes.Errors.First().Description });
            }
            user.EmailConfirmed = true;
        }

        user.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();

        var currentRoles = await userManager.GetRolesAsync(user);
        var roleChanged = !currentRoles.Contains(roleName, StringComparer.OrdinalIgnoreCase);
        if (roleChanged)
        {
            if (currentRoles.Count > 0)
            {
                await userManager.RemoveFromRolesAsync(user, currentRoles);
            }
            await userManager.AddToRoleAsync(user, roleName);
            user.UserType = string.Equals(roleName, "Admin", StringComparison.OrdinalIgnoreCase)
                ? UserTypes.Admin
                : UserTypes.Staff;
        }

        var updateRes = await userManager.UpdateAsync(user);
        if (!updateRes.Succeeded)
        {
            return Results.BadRequest(new { detail = updateRes.Errors.First().Description });
        }

        var statusChanged = false;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var nextStatus = request.Status.Trim().ToUpperInvariant();
            if (nextStatus is not (UserStatus.Active or UserStatus.Locked or UserStatus.Banned))
            {
                return Results.BadRequest(new { detail = "Trạng thái chỉ hỗ trợ ACTIVE, LOCKED hoặc BANNED." });
            }

            if (string.Equals(user.UserType, UserTypes.Admin, StringComparison.OrdinalIgnoreCase) &&
                nextStatus != UserStatus.Active)
            {
                return Results.BadRequest(new { detail = "Không thể khóa hoặc vô hiệu hóa tài khoản Admin." });
            }

            if (!string.Equals(user.Status, nextStatus, StringComparison.OrdinalIgnoreCase))
            {
                user.Status = nextStatus;
                await userManager.UpdateAsync(user);
                statusChanged = true;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.NewPassword))
        {
            var token = await userManager.GeneratePasswordResetTokenAsync(user);
            var passRes = await userManager.ResetPasswordAsync(user, token, request.NewPassword);
            if (!passRes.Succeeded)
            {
                return Results.BadRequest(new { detail = passRes.Errors.First().Description });
            }
        }

        if (roleChanged || (statusChanged && user.Status != UserStatus.Active))
        {
            await db.RefreshTokens
                .Where(rt => rt.UserId == user.Id && rt.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(rt => rt.RevokedAt, DateTime.UtcNow), ct);
        }

        return Results.Ok(new StaffUserDto(
            user.Id,
            user.UserName ?? "",
            user.Email ?? "",
            user.PhoneNumber,
            user.Status ?? UserStatus.Active,
            user.UserType ?? UserTypes.Staff,
            [roleName]));
    }

    private static async Task<IResult> UpdateStaffRole(
        string userId,
        UpdateStaffRoleRequest request,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        ApplicationDbContext db,
        CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return Results.NotFound(new { detail = "Không tìm thấy nhân viên." });
        }

        if (string.Equals(user.UserName, "alice", StringComparison.OrdinalIgnoreCase))
        {
            return Results.BadRequest(new { detail = "Không thể thay đổi vai trò tài khoản Admin mặc định." });
        }

        var roleName = request.Role?.Trim();
        if (string.IsNullOrWhiteSpace(roleName) || !await roleManager.RoleExistsAsync(roleName))
        {
            return Results.BadRequest(new { detail = "Vai trò không hợp lệ." });
        }

        var currentRoles = await userManager.GetRolesAsync(user);
        if (currentRoles.Count > 0)
        {
            await userManager.RemoveFromRolesAsync(user, currentRoles);
        }

        await userManager.AddToRoleAsync(user, roleName);

        user.UserType = string.Equals(roleName, "Admin", StringComparison.OrdinalIgnoreCase)
            ? UserTypes.Admin
            : string.Equals(roleName, "Customer", StringComparison.OrdinalIgnoreCase)
                ? UserTypes.Customer
                : UserTypes.Staff;
        await userManager.UpdateAsync(user);

        // Revoke active refresh tokens so the new role takes effect on refresh
        await db.RefreshTokens
            .Where(rt => rt.UserId == user.Id && rt.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(rt => rt.RevokedAt, DateTime.UtcNow), ct);

        return Results.Ok(new StaffUserDto(
            user.Id,
            user.UserName ?? "",
            user.Email ?? "",
            user.PhoneNumber,
            user.Status ?? UserStatus.Active,
            user.UserType,
            [roleName]));
    }

    private static async Task<IResult> UpdateStaffStatus(
        string userId,
        UpdateStaffStatusRequest request,
        UserManager<ApplicationUser> userManager,
        ApplicationDbContext db,
        CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return Results.NotFound(new { detail = "Không tìm thấy nhân viên." });
        }

        if (string.Equals(user.UserType, UserTypes.Admin, StringComparison.OrdinalIgnoreCase))
        {
            return Results.BadRequest(new { detail = "Không thể khóa hoặc vô hiệu hóa tài khoản Admin." });
        }

        var status = request.Status?.Trim().ToUpperInvariant();
        if (status is not (UserStatus.Active or UserStatus.Locked or UserStatus.Banned))
        {
            return Results.BadRequest(new { detail = "Trạng thái chỉ hỗ trợ ACTIVE, LOCKED hoặc BANNED." });
        }

        user.Status = status;
        await userManager.UpdateAsync(user);

        if (status != UserStatus.Active)
        {
            await db.RefreshTokens
                .Where(rt => rt.UserId == user.Id && rt.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(rt => rt.RevokedAt, DateTime.UtcNow), ct);
        }

        return Results.Ok(new { id = user.Id, status = user.Status });
    }
}
