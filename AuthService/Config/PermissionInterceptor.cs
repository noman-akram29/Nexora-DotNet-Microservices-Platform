using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using CommonService.Caching;
using CommonService.Common;
using CommonService.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace AuthService.Config;

/// <summary>
/// Checks API access permissions based on Role permissions — retrieved from Redis Cache.
/// Automatically runs before every request (IAsyncAuthorizationFilter).
///
/// New version: No database queries required; retrieves data from Redis in milliseconds (< 2 ms).
/// </summary>
public class PermissionInterceptor : IAsyncAuthorizationFilter
{
    private readonly IPermissionCacheService _permissionCache;
    private readonly ILogger<PermissionInterceptor> _logger;

    public PermissionInterceptor(IPermissionCacheService permissionCache, ILogger<PermissionInterceptor> logger)
    {
        _permissionCache = permissionCache;
        _logger = logger;
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var path = context.HttpContext.Request.Path.Value?.ToLower() ?? "";
        var method = context.HttpContext.Request.Method.ToUpper();

        // 1. Skip explicitly anonymous and narrowly exempt endpoints.
        var normalizedPath = path.TrimEnd('/');
        if (normalizedPath.Length == 0) normalizedPath = "/";
        if (IsPermissionExempt(context, normalizedPath, method)) return;
        if (HasAdminRoleAuthorization(context)) return;

        // 2. User must be authenticated (valid JWT)
        var userPrincipal = context.HttpContext.User;
        if (!userPrincipal.Identity?.IsAuthenticated ?? true) return;

        // 3. Get email from the token claims
        var email = userPrincipal.FindFirst(ClaimTypes.Email)?.Value;
        if (string.IsNullOrEmpty(email))
        {
            SetForbiddenResponse(context, "User information was not found in the token.");
            return;
        }

        // 4. Retrieve permissions from Redis (instead of querying the database)
        var permissions = await _permissionCache.GetAsync(email);

        if (permissions == null || permissions.Count == 0)
        {
            _logger.LogWarning("Permission cache miss for {Email} — Redis has no cached permissions or the cache has expired.", email);
            SetForbiddenResponse(context, "Your session has expired. Please sign in again.");
            return;
        }

        // 5. Check permissions: Is there a permission matching the path and method?
        var hasPermission = permissions.Any(p =>
            MatchPath(p.ApiPath, path) &&
            p.Method.Equals(method, StringComparison.OrdinalIgnoreCase));

        if (!hasPermission)
        {
            _logger.LogWarning("Access denied for user {Email}: {Method} {Path}", email, method, path);
            SetForbiddenResponse(context, $"You do not have permission to access: {method} {path}");
        }
    }

    /// <summary>Matches paths containing wildcards such as {id}, {param}, etc.</summary>
    private static bool MatchPath(string pattern, string actualPath)
    {
        var regexPattern = "^" + Regex.Replace(
            pattern.ToLower(), @"\{[^}]+\}", "[^/]+") + "$";
        return Regex.IsMatch(actualPath.ToLower(), regexPattern);
    }

    private static bool IsPermissionExempt(
        AuthorizationFilterContext context, string path, string method)
    {
        var hasAllowAnonymousMetadata =
            context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any()
            || context.Filters.OfType<IAllowAnonymousFilter>().Any();

        if (hasAllowAnonymousMetadata)
            return true;

        // Swagger is exempt only at its route boundary.
        if (path.Equals("/swagger", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/swagger/", StringComparison.OrdinalIgnoreCase))
            return true;

        // Authenticated self-service endpoints: exact method and path only.
        return
            (method == "GET" && path.Equals("/api/v1/auth/account", StringComparison.OrdinalIgnoreCase))
            || (method == "PUT" && path.Equals("/api/v1/auth/email", StringComparison.OrdinalIgnoreCase))
            || (method == "POST" && path.Equals("/api/v1/auth/logout", StringComparison.OrdinalIgnoreCase))
            || (method == "PATCH" && path.Equals("/api/v1/auth/change-password", StringComparison.OrdinalIgnoreCase));
    }

    private static bool HasAdminRoleAuthorization(AuthorizationFilterContext context)
    {
        var endpointRequiresAdmin = context.ActionDescriptor.EndpointMetadata
            .OfType<IAuthorizeData>()
            .Any(data => data.Roles?
                .Split(',')
                .Any(role => string.Equals(
                    role.Trim(),
                    "ADMIN",
                    StringComparison.OrdinalIgnoreCase)) == true);

        if (endpointRequiresAdmin)
            return true;

        return context.Filters.OfType<AuthorizeFilter>().Any(filter =>
            filter.Policy?.Requirements
                .OfType<Microsoft.AspNetCore.Authorization.Infrastructure.RolesAuthorizationRequirement>()
                .Any(requirement => requirement.AllowedRoles
                    .Contains("ADMIN", StringComparer.OrdinalIgnoreCase)) == true);
    }
    private static void SetForbiddenResponse(AuthorizationFilterContext context, string message)
    {
        context.Result = new JsonResult(new ApiResponse<object>
        {
            StatusCode = 403,
            Error = "Forbidden",
            Message = message,
            Data = null
        })
        { StatusCode = (int)HttpStatusCode.Forbidden };
    }
}
