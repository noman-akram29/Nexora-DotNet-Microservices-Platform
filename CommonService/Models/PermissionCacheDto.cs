namespace CommonService.Models;

/// <summary>
/// DTO stores information of 1 Permission into Redis Cache.
/// Redis Key: "perm:{email}" — Value: array of PermissionCacheDto[]
/// TTL is equal to the lifespan of the AccessToken.
/// </summary>
public class PermissionCacheDto
{
    public string ApiPath { get; set; } = string.Empty;
    public string Method { get; set; } = string.Empty;
    public string Module { get; set; } = string.Empty;
}
