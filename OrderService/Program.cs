using CommonService.Extensions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using OrderService.Data;
using OrderService.Repository;
using OrderService.Repository.Interfaces;
using OrderService.Services;
using OrderService.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseNexoraLogging("OrderService");

// =========================================================
// DATABASE
// =========================================================
builder.Services.AddDbContext<OrderDbContext>(options =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default"));
});

// =========================================================
// REPOSITORY & SERVICES
// =========================================================
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IOrderService, OrderServiceImpl>();

// ProductService HTTP Client
builder.Services.AddHttpClient("ProductService", client =>
{
    var baseUrl = builder.Configuration["ProductService:BaseUrl"]
                  ?? "http://productservice:8080";

    client.BaseAddress = new Uri(baseUrl);
    client.Timeout = TimeSpan.FromSeconds(10);
});

// =========================================================
// MASSTRANSIT & RABBITMQ
// =========================================================
builder.Services.AddMassTransit(x =>
{
    x.SetKebabCaseEndpointNameFormatter();

    // Register Consumers
    x.AddConsumer<OrderService.Consumers.OrderUserRegisteredConsumer>();
    x.AddConsumer<OrderService.Consumers.OrderUserEmailUpdatedConsumer>();
    x.AddConsumer<OrderService.Consumers.OrderPaymentSucceededConsumer>();

    // Transactional Outbox Pattern
    x.AddEntityFrameworkOutbox<OrderDbContext>(o =>
    {
        o.UsePostgres();
        o.UseBusOutbox();
    });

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
// CONTROLLERS & RESPONSE FORMATTING
// =========================================================
builder.Services.AddControllers(options =>
{
    options.Filters.Add<CommonService.Filters.FormatResponseFilter>();
    options.Filters.Add<CommonService.Filters.RequiresPermissionFilter>();
})
.AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(
        new System.Text.Json.Serialization.JsonStringEnumConverter()
    );
});

// =========================================================
// REDIS CACHE
// =========================================================
builder.Services.AddCommonRedisCache(
    builder.Configuration,
    "MicroserviceShop_Order_");

builder.Services.AddPermissionCache(builder.Configuration);

// =========================================================
// JWT AUTHENTICATION
// =========================================================
builder.Services.AddCommonJwtAuthentication(builder.Configuration);

// =========================================================
// SWAGGER
// =========================================================
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// =========================================================
// HEALTH CHECKS
// /health/live  = Process health (no dependency checks)
// /health/ready = PostgreSQL + RabbitMQ + Redis
// Redis failure = Degraded (HTTP 200)
// RabbitMQ failure = Degraded (HTTP 200, MassTransit reports endpoint state)
// PostgreSQL failure = Unhealthy (HTTP 503)
// =========================================================
builder.Services.AddCommonHealthChecks()
    .AddDbReadiness<OrderDbContext>()
    .AddRedisReadiness();

// Metrics: GET /metrics in Prometheus format (scraped by Prometheus over the private network)
builder.Services.AddCommonObservability("OrderService");

// =========================================================
// BUILD APPLICATION
// =========================================================
var app = builder.Build();

// Serve /metrics before authentication; it is never routed through the gateway or edge.
app.UseCommonMetrics();

// =========================================================
// MIDDLEWARE
// =========================================================
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCommonErrorHandling("OrderService");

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
        .GetRequiredService<OrderDbContext>();

    if (dbContext.Database.GetPendingMigrations().Any())
    {
        dbContext.Database.Migrate();
    }
}

// =========================================================
// RUN
// =========================================================
app.Run();