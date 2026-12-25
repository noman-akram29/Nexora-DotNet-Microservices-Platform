
using CommonService.Extensions;
using MassTransit;
using NotificationService.Consumers;
using NotificationService.Services;
using NotificationService.Services.Interface;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseNexoraLogging("NotificationService");

// Email Service
builder.Services.AddScoped<IEmailService, EmailService>();

// MassTransit & RabbitMQ
builder.Services.AddMassTransit(x =>
{
    // RabbitMQ failure should make readiness Unhealthy (HTTP 503).
    x.ConfigureHealthCheckOptions(options =>
    {
        options.MinimalFailureStatus = HealthStatus.Unhealthy;
    });

    // Register Consumer
    x.AddConsumer<OtpRequestedConsumer>();

    x.SetKebabCaseEndpointNameFormatter();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(
            builder.Configuration["RabbitMQ:Host"] ?? "localhost",
            ushort.Parse(builder.Configuration["RabbitMQ:Port"] ?? "5600"),
            "/",
            h =>
            {
                h.Username(builder.Configuration["RabbitMQ:Username"] ?? "guest");
                h.Password(builder.Configuration["RabbitMQ:Password"] ?? "guest");
            });

        // Automatically configure the queue for all consumers
        cfg.UseMessageRetry(r => r.Interval(3, TimeSpan.FromSeconds(5)));
        cfg.ConfigureEndpoints(context);
    });
});

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Health checks: /health/live and /health/ready
builder.Services.AddCommonHealthChecks();

// Metrics: GET /metrics in Prometheus format (scraped by Prometheus over the private network)
builder.Services.AddCommonObservability("NotificationService");

var app = builder.Build();

// Serve /metrics before authentication; it is never routed through the gateway or edge.
app.UseCommonMetrics();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapCommonHealthChecks();

app.Run();
