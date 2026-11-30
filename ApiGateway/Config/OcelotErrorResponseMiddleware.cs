using System.Text.Json;

namespace ApiGateway.Config;

/// <summary>
/// Middleware that wraps Ocelot error responses into the standard ApiResponse JSON format.
///
/// Problem: Ocelot handles JWT authentication through its own pipeline → bypassing
/// JwtBearer's OnChallenge/OnForbidden events → 401/403 responses return an empty body.
///
/// Solution: Use the Response.OnStarting callback instead of swapping MemoryStream.
/// The callback runs BEFORE the response is sent → only intervenes when necessary, with zero overhead.
///
/// Correct placement: ApiGateway — because JWT-related 401/403 errors occur at the Gateway,
/// and requests never reach the underlying microservices.
/// </summary>
public class OcelotErrorResponseMiddleware
{
    private readonly RequestDelegate _next;

    public OcelotErrorResponseMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Register a callback that runs BEFORE the response headers are sent.
        // At this point, the response has not been sent yet → StatusCode,
        // ContentType, and the response body can still be modified. No stream swapping → no memory overhead.
        context.Response.OnStarting(async () =>
        {
            var statusCode = context.Response.StatusCode;

            /// Only handle common error status codes from Ocelot/Gateway.
            if (statusCode is not (401 or 403 or 404 or 500))
                return;

            // If Content-Type is already JSON → the service has already returned a standard response, so skip it.
            var contentType = context.Response.ContentType ?? "";
            if (contentType.Contains("application/json"))
                return;

            var (errorName, message) = statusCode switch
            {
                401 => ("Unauthorized", "You are not authenticated, or your token has expired."),
                403 => ("Forbidden", "You do not have permission to access this resource."),
                404 => ("Not Found", "The requested resource was not found on the API Gateway."),
                500 => ("Internal Server Error", "An internal API Gateway error occurred while processing the request."),
                _ => ("Error", "An error occurred.")
            };

            var response = new
            {
                statusCode,
                error = errorName,
                message,
                data = (object?)null
            };

            context.Response.ContentType = "application/json";
            var json = JsonSerializer.Serialize(response);
            await context.Response.WriteAsync(json);
        });

        await _next(context);
    }
}
