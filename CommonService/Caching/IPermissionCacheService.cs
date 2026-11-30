using CommonService.Models;

namespace CommonService.Caching;

public interface IPermissionCacheService
{
    Task<List<PermissionCacheDto>?> GetAsync(string email);

    Task SetAsync(
        string email,
        List<PermissionCacheDto> permissions,
        TimeSpan expiration);

    Task RemoveAsync(string email);
}
