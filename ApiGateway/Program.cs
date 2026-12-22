using ApiGateway.Config;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

// 1. Load the ocelot.json file
builder.Configuration
    .AddJsonFile("ocelot.json", optional: false, reloadOnChange: true);

// 2. JWT — Config/JwtConfiguration.cs
builder.Services.AddAppJwt(builder.Configuration);

// 3. CORS — Config/CorsConfiguration.cs
builder.Services.AddAppCors();

// 4. Register BFF services
builder.Services.AddControllers();
builder.Services.AddHttpClient();
builder.Services.AddHttpClient("HealthProbe", client =>
{
    client.Timeout = TimeSpan.FromSeconds(3);
});

// 5. Ocelot
builder.Services.AddOcelot();

// Metrics (OpenTelemetry -> Prometheus format): request rate, errors and latency seen at the front door.
builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("ApiGateway"))
    .WithMetrics(metrics => metrics
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation()
        .AddPrometheusExporter())
    .WithTracing(tracing =>
    {
        // The gateway starts every trace: it creates the root span and passes the trace id on to each service it calls.
        tracing
            .AddAspNetCoreInstrumentation(options => options.Filter = context =>
                !context.Request.Path.StartsWithSegments("/health")
                && !context.Request.Path.StartsWithSegments("/metrics"))
            .AddHttpClientInstrumentation();

        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("OTEL_EXPORTER_OTLP_ENDPOINT"))
            || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("OTEL_EXPORTER_OTLP_TRACES_ENDPOINT")))
        {
            tracing.AddOtlpExporter();
        }
    });

var app = builder.Build();

// Serve /metrics BEFORE Ocelot (Ocelot would otherwise try to route it downstream).
app.UseOpenTelemetryPrometheusScrapingEndpoint();

// Process liveness does not depend on downstream services.
app.MapGet("/health/live", () => Results.Ok(new
{
    status = "Healthy"
}));

// Readiness checks every unique downstream host used by the Ocelot route configuration.
app.MapGet("/health/ready", async (IHttpClientFactory httpClientFactory) =>
{
    var routes = app.Configuration.GetSection("Routes").Get<List<OcelotRouteProbe>>() ?? [];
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
});

app.UseCors(CorsConfiguration.PolicyName);
app.UseAuthentication();
app.UseAuthorization();

// Wrap empty 401/403 responses from Ocelot in a JSON ApiResponse
app.UseMiddleware<OcelotErrorResponseMiddleware>();

// Map Gateway-specific controllers (such as ProfileController)
app.MapControllers();

// MUST be placed last
await app.UseOcelot();

app.Run();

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
