using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace eShop.ServiceDefaults.Rbac;

public sealed class PermissionRequirement(string permission) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
}

public sealed class PermissionAuthorizationHandler(RbacCacheService rbacCache)
    : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            return;
        }

        var roles = context.User.Claims
            .Where(c => c.Type == ClaimTypes.Role || c.Type == "role")
            .Select(c => c.Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (roles.Count == 0)
        {
            return;
        }

        if (roles.Any(r => string.Equals(r, "Admin", StringComparison.OrdinalIgnoreCase)))
        {
            context.Succeed(requirement);
            return;
        }

        var permissions = await rbacCache.GetPermissionsForRolesAsync(roles);
        if (permissions.Contains(requirement.Permission, StringComparer.OrdinalIgnoreCase))
        {
            context.Succeed(requirement);
        }
    }
}

public sealed class PermissionAuthorizationPolicyProvider(IOptions<AuthorizationOptions> options)
    : DefaultAuthorizationPolicyProvider(options)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        var existing = await base.GetPolicyAsync(policyName);
        if (existing is not null)
        {
            return existing;
        }

        if (Permissions.IsKnown(policyName))
        {
            return new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new PermissionRequirement(policyName))
                .Build();
        }

        return null;
    }
}

public static class RbacServiceCollectionExtensions
{
    public static IHostApplicationBuilder AddRbacAuthorization(
        this IHostApplicationBuilder builder,
        bool registerGrpcSource = true)
    {
        if (!string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("redis")))
        {
            builder.AddRedisDistributedCache("redis");
        }

        builder.Services.AddHybridCache();
        builder.Services.AddSingleton<RbacCacheService>();
        builder.Services.AddHostedService<RbacCacheInvalidatorService>();
        builder.Services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();
        builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionAuthorizationPolicyProvider>();

        builder.Services.AddAuthorizationBuilder()
            .AddPolicy("StaffOrAdmin", policy =>
                policy.RequireClaim("user_type", "STAFF", "ADMIN"));

        if (registerGrpcSource)
        {
            var identityGrpcUrl = builder.Configuration["Identity:GrpcUrl"] ?? "http://localhost:5244";
#pragma warning disable EXTEXP0001
            builder.Services.AddGrpcClient<Grpc.Rbac.RbacClient>(client =>
            {
                client.Address = new(identityGrpcUrl);
            })
            .RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
            builder.Services.AddScoped<IRbacRolePermissionSource, GrpcRbacRolePermissionSource>();
        }

        return builder;
    }
}
