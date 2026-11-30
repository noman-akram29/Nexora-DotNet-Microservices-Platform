namespace CommonService.Filters;

/// <summary>
/// Marks the Controller/Action that needs to check Permission from Redis Cache.
/// 
/// Usage:
///   [RequiresPermission("GET", "/api/v1/admin/accounts-page")]
///   public class AccountPageController : ControllerBase { ... }
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class RequiresPermissionAttribute : Attribute
{
    public string Method { get; }
    public string ApiPath { get; }

    public RequiresPermissionAttribute(string method, string apiPath)
    {
        Method = method.ToUpper();
        ApiPath = apiPath.ToLower();
    }
}
