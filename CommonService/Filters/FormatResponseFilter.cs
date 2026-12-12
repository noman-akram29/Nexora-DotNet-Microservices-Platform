using CommonService.Annotations;
using CommonService.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc;

namespace CommonService.Filters;

/// <summary>
/// Action Filter automatically wraps all ObjectResult into standard ApiResponse[T].
/// Register once in Program.cs, all Controllers are applied automatically.
/// </summary>
public class FormatResponseFilter : IAsyncResultFilter
{
    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        // Skip Swagger UI
        var path = context.HttpContext.Request.Path.Value ?? "";
        if (path.StartsWith("/swagger") || path.StartsWith("/api-docs"))
        {
            await next();
            return;
        }

        if (context.Result is ObjectResult objectResult)
        {
            var statusCode = objectResult.StatusCode ?? context.HttpContext.Response.StatusCode;

            // Skip if it's already an ApiResponse (to avoid wrapping twice)
            if (objectResult.Value is ApiResponse<object>)
            {
                await next();
                return;
            }

            // ---- Handling Error Responses (>= 400) ----
            if (statusCode >= 400)
            {
                context.HttpContext.Response.ContentType = "application/json";
                var errorMessage = ExtractMessage(objectResult.Value) ?? "An error occurred.";
                objectResult.Value = new ApiResponse<object>
                {
                    StatusCode = statusCode,
                    Error = GetErrorName(statusCode),
                    Message = errorMessage,
                    Data = null
                };
                await next();
                return;
            }

           // ---- Handle Successful Response ----
            var apiMessageAttr = context.ActionDescriptor.EndpointMetadata
                .OfType<ApiMessageAttribute>()
                .FirstOrDefault();

            objectResult.Value = new ApiResponse<object>
            {
                StatusCode = statusCode,
                Error = null,
                Message = apiMessageAttr?.Message ?? "Success",
                Data = objectResult.Value
            };
        }

        await next();
    }

    private static string? ExtractMessage(object? value)
    {
        if (value == null) return null;
        if (value is string str) return str;

        // Preserve field-level ApiController validation errors rather than hiding
        // them behind the generic response.
        if (value is ValidationProblemDetails validationProblem)
        {
            var validationMessages = validationProblem.Errors
                .SelectMany(error => error.Value.Select(message => error.Key + ": " + message))
                .Where(message => !string.IsNullOrWhiteSpace(message))
                .ToArray();

            if (validationMessages.Length > 0)
                return string.Join(" ", validationMessages);
        }

        var prop = value.GetType().GetProperty("Message") ?? value.GetType().GetProperty("message");
        return prop?.GetValue(value)?.ToString();
    }

    private static string GetErrorName(int statusCode) => statusCode switch
    {
        400 => "Bad Request",
        401 => "Unauthorized",
        403 => "Forbidden",
        404 => "Not Found",
        409 => "Conflict",
        422 => "Unprocessable Entity",
        500 => "Internal Server Error",
        _ => "Error"
    };
}
