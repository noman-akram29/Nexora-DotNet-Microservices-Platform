using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ApiGateway.Config;

public static class HealthConfiguration
{
    public static void MapApiGatewayHealth(this IApplicationBuilder app, IConfiguration configuration)
    {
        app.Map("/health", health => health.Run(async context =>
        {
            var path = context.Request.Path.Value?.TrimEnd('/');
            if (string.Equals(path, "/live", StringComparison.OrdinalIgnoreCase))
            {
                await Results.Ok(new { status = "Healthy" }).ExecuteAsync(context);
                return;
            }

            if (!string.Equals(path, "/ready", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            var result = await GetReadinessResultAsync(
                context.RequestServices.GetRequiredService<IHttpClientFactory>(),
                configuration);
            await result.ExecuteAsync(context);
        }));
    }

    private static async Task<IResult> GetReadinessResultAsync(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration)
    {
        var routes = configuration.GetSection("Routes").Get<List<OcelotRouteProbe>>() ?? [];
        var targets = routes
            .SelectMany(route => (route.DownstreamHostAndPorts ?? [])
                .Where(target => !string.IsNullOrWhiteSpace(target.Host))
                .Select(target =>
                {
                    var scheme = string.IsNullOrWhiteSpace(route.DownstreamScheme)
                        ? "http"
                        : route.DownstreamScheme;
                    var port = target.Port > 0 ? $":{target.Port}" : string.Empty;
                    return new
                    {
                        Name = target.Host ?? "unknown",
                        Url = $"{scheme}://{target.Host}{port}/health/ready"
                    };
                }))
            .DistinctBy(target => target.Url)
            .ToList();

        var entries = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        var hasUnhealthyTarget = false;

        foreach (var target in targets)
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                using var response = await httpClientFactory.CreateClient("HealthProbe")
                    .GetAsync(target.Url, timeout.Token);

                hasUnhealthyTarget |= !response.IsSuccessStatusCode;
                entries[target.Name] = new
                {
                    status = response.IsSuccessStatusCode ? "Healthy" : "Unhealthy",
                    url = target.Url,
                    httpStatus = (int)response.StatusCode
                };
            }
            catch (Exception ex)
            {
                hasUnhealthyTarget = true;
                entries[target.Name] = new
                {
                    status = "Unhealthy",
                    url = target.Url,
                    error = ex.GetType().Name
                };
            }
        }

        var isHealthy = entries.Count == targets.Count && !hasUnhealthyTarget;

        return isHealthy
            ? Results.Ok(new { status = "Healthy", entries })
            : Results.Json(new { status = "Unhealthy", entries }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}

internal sealed class OcelotRouteProbe
{
    public string? DownstreamScheme { get; set; }
    public List<OcelotHostProbe>? DownstreamHostAndPorts { get; set; }
}

internal sealed class OcelotHostProbe
{
    public string? Host { get; set; }
    public int Port { get; set; }
}
