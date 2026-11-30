using CommonService.Caching;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace CommonService.Extensions;

public static class PermissionCacheExtensions
{
    public static IServiceCollection AddPermissionCache(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var redisConfiguration = configuration.GetConnectionString("Redis");

        if (string.IsNullOrWhiteSpace(redisConfiguration))
            throw new InvalidOperationException(
                "Redis connection string is missing.");

        services.AddSingleton<IConnectionMultiplexer>(_ =>
            ConnectionMultiplexer.Connect(redisConfiguration));

        services.AddSingleton<IPermissionCacheService, RedisPermissionCacheService>();

        return services;
    }
}
