
using CommonService.Extensions;
using CustomerService.Data;
using CustomerService.Repository;
using CustomerService.Repository.Interface;
using MassTransit;
using CustomerService.Services;
using CustomerService.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseNexoraLogging("CustomerService");

// Database
builder.Services.AddDbContext<CustomerDbContext>(options =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default"));
});

// Repository & Service
builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();
builder.Services.AddScoped<ICustomerService, CustomerServiceImpl>();

// MinIO Media Service (IMediaService)
builder.Services.AddCommonMediaService(builder.Configuration);

// MassTransit & RabbitMQ
builder.Services.AddMassTransit(x =>
{
    // RabbitMQ failure should make readiness Unhealthy (HTTP 503).
    x.ConfigureHealthCheckOptions(options =>
    {
        options.MinimalFailureStatus = HealthStatus.Unhealthy;
    });

    // Đăng ký Consumer
    x.AddConsumer<CustomerService.Consumers.UserRegisteredConsumer>();
    x.AddConsumer<CustomerService.Consumers.UserEmailUpdatedConsumer>();
    x.AddConsumer<CustomerService.Consumers.CustomerOrderStatusChangedConsumer>();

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

        cfg.ConfigureEndpoints(context);
    });
});

// Global Exception Handler + 404 Fallback
builder.Services.AddCommonApiServices();

builder.Services.AddCommonRedisCache(builder.Configuration, "MicroserviceShop_Customer_");
builder.Services.AddPermissionCache(builder.Configuration);
builder.Services.AddCommonJwtAuthentication(builder.Configuration);

// Controllers + GlobalFilter
builder.Services.AddControllers(options =>
{
    options.Filters.Add<CommonService.Filters.FormatResponseFilter>();
    options.Filters.Add<CommonService.Filters.RequiresPermissionFilter>();
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "CustomerService API", Version = "v1" });
});

// Health checks: DB + RabbitMQ; Redis only degrades.
builder.Services.AddCommonHealthChecks()
    .AddDbReadiness<CustomerDbContext>()
    .AddRedisReadiness();

// Metrics: GET /metrics in Prometheus format (scraped by Prometheus over the private network)
builder.Services.AddCommonObservability("CustomerService");

var app = builder.Build();

// Serve /metrics before authentication; it is never routed through the gateway or edge.
app.UseCommonMetrics();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCommonErrorHandling("CustomerService");

app.UseAuthentication();
app.UseAuthorization();

app.MapCommonHealthChecks();
app.MapControllers();

app.Run();
