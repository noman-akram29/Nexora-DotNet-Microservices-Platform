using CommonService.Extensions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using ReportService.Consumers;
using ReportService.Data;
using ReportService.Repository;
using ReportService.Repository.Interface;
using ReportService.Services;
using ReportService.Services.Interface;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseNexoraLogging("ReportService");

// =========================================================
// DATABASE
// =========================================================
builder.Services.AddDbContext<ReportDbContext>(options =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default"));
});

// =========================================================
// REPOSITORY & SERVICES
// =========================================================
builder.Services.AddScoped<IRevenueReportRepository, RevenueReportRepository>();
builder.Services.AddScoped<IStockSnapshotRepository, StockSnapshotRepository>();
builder.Services.AddScoped<IReportService, ReportServiceImpl>();

// =========================================================
// MASSTRANSIT & RABBITMQ
// =========================================================
builder.Services.AddMassTransit(x =>
{
    x.SetKebabCaseEndpointNameFormatter();

    // Register Consumers
    x.AddConsumer<OrderCompletedConsumer>();
    x.AddConsumer<ProductStockChangedConsumer>();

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

        // Automatically configure consumer endpoints
        cfg.ConfigureEndpoints(context);
    });
});

// =========================================================
// COMMON API SERVICES
// =========================================================
builder.Services.AddCommonApiServices();

// =========================================================
// REDIS CACHE
// =========================================================
builder.Services.AddCommonRedisCache(
    builder.Configuration,
    "MicroserviceShop_Report_");

builder.Services.AddPermissionCache(builder.Configuration);

// =========================================================
// JWT AUTHENTICATION
// =========================================================
builder.Services.AddCommonJwtAuthentication(builder.Configuration);

// =========================================================
// CONTROLLERS & RESPONSE FORMATTING
// =========================================================
builder.Services.AddControllers(options =>
{
    options.Filters.Add<CommonService.Filters.FormatResponseFilter>();
    options.Filters.Add<CommonService.Filters.RequiresPermissionFilter>();
});

// =========================================================
// SWAGGER
// =========================================================
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "ReportService API",
        Version = "v1"
    });
});

// =========================================================
// HEALTH CHECKS
// /health/live  = Process health (no dependency checks)
// /health/ready = PostgreSQL + RabbitMQ + Redis
// Redis failure = Degraded (HTTP 200)
// RabbitMQ failure = MassTransit-reported health status
// PostgreSQL failure = Unhealthy (HTTP 503)
// =========================================================
builder.Services.AddCommonHealthChecks()
    .AddDbReadiness<ReportDbContext>()
    .AddRedisReadiness();

// Metrics: GET /metrics in Prometheus format (scraped by Prometheus over the private network)
builder.Services.AddCommonObservability("ReportService");

// =========================================================
// BUILD APPLICATION
// =========================================================
var app = builder.Build();

// Serve /metrics before authentication; it is never routed through the gateway or edge.
app.UseCommonMetrics();

// =========================================================
// SWAGGER
// =========================================================
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// =========================================================
// MIDDLEWARE
// =========================================================
app.UseCommonErrorHandling("ReportService");

app.UseAuthentication();
app.UseAuthorization();

// =========================================================
// ENDPOINTS
// =========================================================
app.MapCommonHealthChecks();
app.MapControllers();

// =========================================================
// OPTIONAL DATABASE AUTO-MIGRATION
// =========================================================
// Production schema changes are handled by migration jobs.
// Enable only for local experiments using Database:AutoMigrate=true.
if (app.Configuration["Database:AutoMigrate"] == "true")
{
    using var scope = app.Services.CreateScope();

    var dbContext = scope.ServiceProvider
        .GetRequiredService<ReportDbContext>();

    if (dbContext.Database.GetPendingMigrations().Any())
    {
        dbContext.Database.Migrate();
    }
}

// =========================================================
// RUN
// =========================================================
app.Run();
