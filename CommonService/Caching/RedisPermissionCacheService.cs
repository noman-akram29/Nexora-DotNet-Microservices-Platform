using System.Text.Json;
using CommonService.Models;
using StackExchange.Redis;

namespace CommonService.Caching;

public sealed class RedisPermissionCacheService : IPermissionCacheService
{
    private const string KeyPrefix = "MicroserviceShop_Permissions:perm:";

    private readonly IDatabase _database;

    public RedisPermissionCacheService(IConnectionMultiplexer connection)
    {
        _database = connection.GetDatabase();
    }

    private static string BuildKey(string email)
    {
        return KeyPrefix + email.Trim().ToLowerInvariant();
    }

    public async Task<List<PermissionCacheDto>?> GetAsync(string email)
    {
        var value = await _database.StringGetAsync(BuildKey(email));

        if (value.IsNullOrEmpty)
            return null;

        return JsonSerializer.Deserialize<List<PermissionCacheDto>>(value.ToString());
    }

    public async Task SetAsync(
        string email,
        List<PermissionCacheDto> permissions,
        TimeSpan expiration)
    {
        if (expiration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(expiration));

        var json = JsonSerializer.Serialize(permissions);

        await _database.StringSetAsync(
            BuildKey(email),
            json,
            expiration);
    }

    public async Task RemoveAsync(string email)
    {
        await _database.KeyDeleteAsync(BuildKey(email));
    }
}
