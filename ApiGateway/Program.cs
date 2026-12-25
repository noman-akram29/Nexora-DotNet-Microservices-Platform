using CommonService.Extensions;
using ApiGateway.Config;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseNexoraLogging("ApiGateway");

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

// Handle health requests before Ocelot, which otherwise treats them as unrouted gateway requests.
app.MapApiGatewayHealth(app.Configuration);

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
