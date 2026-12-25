using CommonService.Extensions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using PaymentService.Consumers;
using PaymentService.Data;
using PaymentService.Repository;
using PaymentService.Repository.Interface;
using PaymentService.Services;
using PaymentService.Services.Interface;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseNexoraLogging("PaymentService");

// =========================================================
// DATABASE
// =========================================================
builder.Services.AddDbContext<PaymentDbContext>(options =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default"));
});

// =========================================================
// REPOSITORY & SERVICES
// =========================================================
builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();
builder.Services.AddScoped<IPaymentService, PaymentServiceImpl>();

// =========================================================
// MASSTRANSIT & RABBITMQ
// =========================================================
builder.Services.AddMassTransit(x =>
{
    x.SetKebabCaseEndpointNameFormatter();

    // Register Consumers
    x.AddConsumer<OrderCreatedConsumer, PaymentOrderCreatedConsumerDefinition>();

    // Transactional Outbox: PaymentSucceeded / PaymentFailed are stored with the
    // payment row and only dispatched after the local transaction commits.
    x.AddEntityFrameworkOutbox<PaymentDbContext>(o =>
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
// REDIS CACHE
// =========================================================
builder.Services.AddCommonRedisCache(
    builder.Configuration,
    "MicroserviceShop_Payment_");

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
        Title = "PaymentService API",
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
    .AddDbReadiness<PaymentDbContext>()
    .AddRedisReadiness();

// Metrics: GET /metrics in Prometheus format (scraped by Prometheus over the private network)
builder.Services.AddCommonObservability("PaymentService");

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

app.UseCommonErrorHandling("PaymentService");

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
        .GetRequiredService<PaymentDbContext>();

    if (dbContext.Database.GetPendingMigrations().Any())
    {
        dbContext.Database.Migrate();
    }
}

// =========================================================
// RUN
// =========================================================
app.Run();
