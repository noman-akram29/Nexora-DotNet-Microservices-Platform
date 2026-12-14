using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace CommonService.Extensions;

/// <summary>
/// Shared telemetry setup (OpenTelemetry).
///  - Metrics: every service exposes GET /metrics in Prometheus format; Prometheus PULLS it every 15 seconds.
///  - Traces:  spans are PUSHED over OTLP to Tempo, but only when OTEL_EXPORTER_OTLP_ENDPOINT is configured.
/// /metrics is for the private network only: the gateway and the edge proxy never route it to the outside world.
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
                .AddPrometheusExporter())           // render everything in Prometheus text format
            .WithTracing(tracing =>
            {
                tracing
                    .AddAspNetCoreInstrumentation(options => options.Filter = IsBusinessRequest) // one span per request
                    .AddHttpClientInstrumentation()  // outgoing HTTP calls, and propagates the trace to the next service
                    .AddSource("MassTransit")        // spans for publishing/consuming messages (RabbitMQ)
                    .AddSource("Npgsql");            // spans for SQL commands

                // Export only when a collector is configured, so running without Tempo stays quiet.
                if (TraceExportConfigured())
                {
                    tracing.AddOtlpExporter();       // endpoint/protocol/sampling come from OTEL_* environment variables
                }
            });

        return services;
    }

    /// <summary>Serves GET /metrics. Call right after Build(), before authentication.</summary>
    public static IApplicationBuilder UseCommonMetrics(this IApplicationBuilder app)
        => app.UseOpenTelemetryPrometheusScrapingEndpoint();

    // Health probes and Prometheus scrapes run every few seconds; tracing them would bury real requests.
    private static bool IsBusinessRequest(HttpContext context)
        => !context.Request.Path.StartsWithSegments("/health")
           && !context.Request.Path.StartsWithSegments("/metrics");

    private static bool TraceExportConfigured()
        => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("OTEL_EXPORTER_OTLP_ENDPOINT"))
           || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("OTEL_EXPORTER_OTLP_TRACES_ENDPOINT"));
}
