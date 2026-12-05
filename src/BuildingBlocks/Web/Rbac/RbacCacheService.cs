using eShop.BuildingBlocks.Web.Rbac.Grpc;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace eShop.BuildingBlocks.Web.Rbac;

public interface IRbacRolePermissionSource
{
    Task<Dictionary<string, string[]>> LoadAllAsync(CancellationToken cancellationToken);
}

public sealed class GrpcRbacRolePermissionSource(Grpc.Rbac.RbacClient client) : IRbacRolePermissionSource
{
    public async Task<Dictionary<string, string[]>> LoadAllAsync(CancellationToken cancellationToken)
    {
        var response = await client.GetAllRolePermissionsAsync(
            new GetAllRolePermissionsRequest(),
            deadline: DateTime.UtcNow.AddSeconds(5),
            cancellationToken: cancellationToken);

        var result = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in response.Roles)
        {
            result[entry.RoleName] = entry.Permissions.ToArray();
        }
        return result;
    }
}

public sealed class RbacCacheService(
    HybridCache cache,
    IServiceProvider serviceProvider,
    ILogger<RbacCacheService> logger)
{
    public const string CacheKey = "rbac:role-permissions";
    public const string InvalidationChannel = "rbac:invalidation";

    private static readonly HybridCacheEntryOptions EntryOptions = new()
    {
        LocalCacheExpiration = TimeSpan.FromMinutes(2),
        Expiration = TimeSpan.FromHours(24)
    };

    public async Task<Dictionary<string, string[]>> GetRolePermissionsAsync(CancellationToken cancellationToken = default)
    {
        return await cache.GetOrCreateAsync(
            CacheKey,
            async cancel =>
            {
                using var scope = serviceProvider.CreateScope();
                var source = scope.ServiceProvider.GetRequiredService<IRbacRolePermissionSource>();
                return await source.LoadAllAsync(cancel);
            },
            EntryOptions,
            cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<string>> GetPermissionsForRolesAsync(
        IEnumerable<string> roles,
        CancellationToken cancellationToken = default)
    {
        var roleList = roles.Where(r => !string.IsNullOrWhiteSpace(r)).ToList();
        if (roleList.Count == 0)
        {
            return [];
        }

        if (roleList.Any(r => string.Equals(r, "Admin", StringComparison.OrdinalIgnoreCase)))
        {
            return Permissions.AdminDefaults;
        }

        var map = await GetRolePermissionsAsync(cancellationToken);
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var role in roleList)
        {
            if (map.TryGetValue(role, out var perms))
            {
                foreach (var p in perms)
                {
                    set.Add(p);
                }
            }
        }

        return set.ToArray();
    }

    public async Task InvalidateAsync(CancellationToken cancellationToken = default)
    {
        await cache.RemoveAsync(CacheKey, cancellationToken);

        var redis = serviceProvider.GetService<IConnectionMultiplexer>();
        if (redis is { IsConnected: true })
        {
            try
            {
                await redis.GetSubscriber().PublishAsync(
                    RedisChannel.Literal(InvalidationChannel),
                    "evict");
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to publish RBAC cache invalidation to Redis.");
            }
        }
    }
}

public sealed class RbacCacheInvalidatorService(
    HybridCache cache,
    IServiceProvider serviceProvider,
    ILogger<RbacCacheInvalidatorService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var redis = serviceProvider.GetService<IConnectionMultiplexer>();
        if (redis is null)
        {
            return;
        }

        try
        {
            var subscriber = redis.GetSubscriber();
            await subscriber.SubscribeAsync(
                RedisChannel.Literal(RbacCacheService.InvalidationChannel),
                async (_, _) =>
                {
                    try
                    {
                        await cache.RemoveAsync(RbacCacheService.CacheKey, CancellationToken.None);
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Failed to evict local RBAC cache on Pub/Sub message.");
                    }
                });

            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "RBAC Redis Pub/Sub subscriber stopped.");
        }
    }
}
