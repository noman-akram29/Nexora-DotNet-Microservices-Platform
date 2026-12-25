using CommonService.Extensions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using ProductService.Consumers;
using ProductService.Data;
using ProductService.Repository;
using ProductService.Repository.Interface;
using ProductService.Services;
using ProductService.Services.Interface;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseNexoraLogging("ProductService");

// =========================================================
// DATABASE
// =========================================================
builder.Services.AddDbContext<ProductDbContext>(options =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default"));
});

// =========================================================
// REPOSITORY & SERVICES
// =========================================================
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<IProductService, ProductServiceImpl>();
builder.Services.AddScoped<ICategoryService, CategoryServiceImpl>();

// =========================================================
// MINIO MEDIA SERVICE
// =========================================================
builder.Services.AddCommonMediaService(builder.Configuration);

// =========================================================
// REDIS CACHE
// =========================================================
builder.Services.AddCommonRedisCache(
    builder.Configuration,
    "MicroserviceShop_Product_");

builder.Services.AddPermissionCache(builder.Configuration);

// =========================================================
// JWT AUTHENTICATION
// =========================================================
builder.Services.AddCommonJwtAuthentication(builder.Configuration);

// =========================================================
// MASSTRANSIT & RABBITMQ
// =========================================================
builder.Services.AddMassTransit(x =>
{
    x.SetKebabCaseEndpointNameFormatter();

    // Register Consumers
    x.AddConsumer<OrderCreatedConsumer, ProductOrderCreatedConsumerDefinition>();
    x.AddConsumer<OrderStatusChangedConsumer>();

    // Transactional Outbox: events (e.g. ProductStockChanged) are written in the same
    // DB transaction as inventory changes, then dispatched by the bus outbox worker.
    x.AddEntityFrameworkOutbox<ProductDbContext>(o =>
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
});

// =========================================================
// SWAGGER
// =========================================================
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "ProductService API",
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
    .AddDbReadiness<ProductDbContext>()
    .AddRedisReadiness();

// Metrics: GET /metrics in Prometheus format (scraped by Prometheus over the private network)
builder.Services.AddCommonObservability("ProductService");

// =========================================================
// BUILD APPLICATION
// =========================================================
var app = builder.Build();

// Serve /metrics before authentication; it is never routed through the gateway or edge.
app.UseCommonMetrics();

// =========================================================
// DEVELOPMENT DATA SEEDING
// =========================================================
var seedDemoCatalog =
    app.Environment.IsDevelopment() ||
    app.Configuration.GetValue<bool>("ProductCatalog:SeedDemoData");

if (seedDemoCatalog)
{
    await using var scope = app.Services.CreateAsyncScope();

    var categoryRepository = scope.ServiceProvider
        .GetRequiredService<ICategoryRepository>();

    var categoryService = scope.ServiceProvider
        .GetRequiredService<ICategoryService>();

    await ProductCategoryBootstrapper.SeedAsync(
        categoryRepository,
        categoryService);

    var productDb = scope.ServiceProvider
        .GetRequiredService<ProductDbContext>();

    var productService = scope.ServiceProvider
        .GetRequiredService<IProductService>();

    await ProductDemoDataBootstrapper.SeedAsync(
        productDb,
        productService);
}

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
app.UseCommonErrorHandling("ProductService");

app.UseAuthentication();
app.UseAuthorization();

// =========================================================
// ENDPOINTS
// =========================================================
app.MapCommonHealthChecks();
app.MapControllers();

// =========================================================
// RUN
// =========================================================
app.Run();
