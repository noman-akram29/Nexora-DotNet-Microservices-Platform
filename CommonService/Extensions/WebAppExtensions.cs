using CommonService.Common;
using CommonService.Exceptions;
using CommonService.Filters;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace CommonService.Extensions;

/// <summary>
/// Extension methods used commonly for all microservices.
/// Focus on configuring Error Handling in one place — avoid repeating code in each Program.cs.
/// </summary>
public static class WebAppExtensions
{
    // =========================================================================
    // IServiceCollection Extensions (builder.Services.xxx)
    // =========================================================================

    /// <summary>
    /// Register GlobalExceptionHandler + ProblemDetails.
    /// Replace the 2 repeated lines in each service:
    ///   builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
    ///   builder.Services.AddProblemDetails();
    /// </summary>
    public static IServiceCollection AddCommonApiServices(this IServiceCollection services)
    {
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails();
        return services;
    }

    // =========================================================================
    // WebApplication Extensions (app.xxx)
    // =========================================================================

    /// <summary>
    /// Register UseExceptionHandler + 404 fallback middleware.
    /// Replaces ~15 lines repeated in each service Program.cs.
    ///
    /// How to use:
    ///   app.UseCommonErrorHandling("ProductService");
    ///
    /// Must be placed BEFORE UseAuthorization and MapControllers.
    /// </summary>
    public static WebApplication UseCommonErrorHandling(
        this WebApplication app,
        string serviceName = "")
    {
        // Catch all thrown exceptions (NotFoundException, BadRequestException, ...)
        // → GlobalExceptionHandler handles them and returns a standard ApiResponse
        app.UseExceptionHandler();

        // Catch 404 from routing (non-existent route)
        // FormatResponseFilter and GlobalExceptionHandler both skip this case because:
        //   - No exception is thrown
        //   - No controller action is selected
        app.Use(async (context, next) =>
        {
            await next();

            if (context.Response.StatusCode == 404 && !context.Response.HasStarted)
            {
                context.Response.ContentType = "application/json";

                var message = string.IsNullOrWhiteSpace(serviceName)
                    ? "The requested API endpoint was not found."
                    : $"The requested API endpoint was not found in {serviceName}.";

                var response = new ApiResponse<object>
                {
                    StatusCode = 404,
                    Error = "Not Found",
                    Message = message,
                    Data = null
                };

                await context.Response.WriteAsJsonAsync(response);
            }
        });

        return app;
    }
}
