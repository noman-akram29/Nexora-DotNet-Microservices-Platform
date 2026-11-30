using CommonService.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Net;

namespace CommonService.Exceptions;

/// <summary>
/// Global Exception Handler - .NET 8+ approach using IExceptionHandler.
/// Centralized handling of all exceptions and returning a standard ApiResponse.
/// Registration: builder.Services.AddExceptionHandler<GlobalExceptionHandler>()
/// </summary>
public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;
    private readonly IHostEnvironment _env;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IHostEnvironment env)
    {
        _logger = logger;
        _env = env;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        _logger.LogError(exception, ">>> Exception occurred: {Message}", exception.Message);

        var response = new ApiResponse<object>();

        switch (exception)
        {
            case NotFoundException notFoundEx:
                httpContext.Response.StatusCode = (int)HttpStatusCode.NotFound;
                response.StatusCode = (int)HttpStatusCode.NotFound;
                response.Error = "Not Found";
                response.Message = notFoundEx.Message;
                break;

            case PermissionException permEx:
                httpContext.Response.StatusCode = (int)HttpStatusCode.Forbidden;
                response.StatusCode = (int)HttpStatusCode.Forbidden;
                response.Error = "Forbidden";
                response.Message = permEx.Message;
                break;

            case BadRequestException badReqEx:
                httpContext.Response.StatusCode = (int)HttpStatusCode.BadRequest;
                response.StatusCode = (int)HttpStatusCode.BadRequest;
                response.Error = "Bad Request";
                response.Message = badReqEx.Message;
                break;

            default:
                httpContext.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
                response.StatusCode = (int)HttpStatusCode.InternalServerError;
                response.Error = "Internal Server Error";
                // Hide error details in Production for security
                response.Message = _env.IsDevelopment()
                    ? exception.Message
                    : "An internal server error occurred. Please try again later.";
                break;
        }

        await httpContext.Response.WriteAsJsonAsync(response, cancellationToken);

        // true = exception has been handled, no need to pass it to any other handler
        return true;
    }
}
