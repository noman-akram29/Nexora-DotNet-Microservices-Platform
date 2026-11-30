using System.Security.Claims;
using System.Text.RegularExpressions;
using CommonService.Caching;
using CommonService.Common;
using CommonService.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace CommonService.Filters;

public class RequiresPermissionFilter : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var permAttr = context.ActionDescriptor.EndpointMetadata
            .OfType<RequiresPermissionAttribute>()
            .FirstOrDefault();

        if (permAttr == null)
            return;

        var user = context.HttpContext.User;

        if (user?.Identity?.IsAuthenticated != true)
        {
            SetResponse(context, 401, "Unauthorized",
                "You are not authenticated, or your token has expired.");
            return;
        }

        var email = user.FindFirst(ClaimTypes.Email)?.Value
                 ?? user.FindFirst("email")?.Value;

        if (string.IsNullOrWhiteSpace(email))
        {
            SetResponse(context, 403, "Forbidden",
                "User information was not found in the token.");
            return;
        }

        var permissionCache = context.HttpContext.RequestServices
            .GetRequiredService<IPermissionCacheService>();

        var permissions = await permissionCache.GetAsync(email);

        if (permissions == null || permissions.Count == 0)
        {
            SetResponse(context, 403, "Forbidden",
                "Your session has expired or you do not have permission. Please sign in again.");
            return;
        }

        var hasPermission = permissions.Any(p =>
            p.Method.Equals(permAttr.Method, StringComparison.OrdinalIgnoreCase) &&
            MatchPath(p.ApiPath, permAttr.ApiPath));

        if (!hasPermission)
        {
            SetResponse(context, 403, "Forbidden",
                $"You do not have permission to access: {permAttr.Method} {permAttr.ApiPath}.");
        }
    }

    private static bool MatchPath(string pattern, string actualPath)
    {
        static string Normalize(string path)
        {
            return Regex.Replace(
                path.Trim(),
                @"\{[^/{}]+\}",
                "{}",
                RegexOptions.CultureInvariant);
        }

        return string.Equals(
            Normalize(pattern),
            Normalize(actualPath),
            StringComparison.OrdinalIgnoreCase);
    }

    private static void SetResponse(
        AuthorizationFilterContext context,
        int statusCode,
        string error,
        string message)
    {
        context.Result = new JsonResult(new ApiResponse<object>
        {
            StatusCode = statusCode,
            Error = error,
            Message = message,
            Data = null
        })
        { StatusCode = statusCode };
    }
}