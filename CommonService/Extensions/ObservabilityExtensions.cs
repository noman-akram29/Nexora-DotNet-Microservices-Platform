using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;

namespace CommonService.Extensions;

/// <summary>
/// Shared metrics setup (OpenTelemetry -> Prometheus format). Every service exposes GET /metrics;
/// Prometheus PULLS it every 15 seconds. The endpoint is for the private network only:
/// the gateway and the edge proxy never route /metrics to the outside world.
/// </summary>
public static class ObservabilityExtensions
{
    public static IServiceCollection AddCommonObservability(this IServiceCollection services, string serviceName)
    {
        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()     // http.server.request.duration: rate, errors, latency (RED)
                .AddHttpClientInstrumentation()     // outgoing HTTP calls (e.g. Order -> Product)
                .AddRuntimeInstrumentation()        // .NET GC, heap, thread pool, exceptions
                .AddMeter("MassTransit")            // message bus: published/consumed/failed messages
                .AddMeter("Npgsql")                 // PostgreSQL driver: connections, commands
                .AddMeter("Microsoft.EntityFrameworkCore")
                .AddPrometheusExporter());          // render everything in Prometheus text format

        return services;
    }

    /// <summary>Serves GET /metrics. Call right after Build(), before authentication.</summary>
    public static IApplicationBuilder UseCommonMetrics(this IApplicationBuilder app)
        => app.UseOpenTelemetryPrometheusScrapingEndpoint();
}
