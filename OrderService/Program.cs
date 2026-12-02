using CommonService.Extensions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using OrderService.Data;
using OrderService.Repository;
using OrderService.Repository.Interface;
using OrderService.Services;
using OrderService.Services.Interface;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<OrderDbContext>(options =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default"));
});

builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IOrderService, OrderServiceImpl>();
builder.Services.AddHttpClient("ProductService", client =>
{
var baseUrl = builder.Configuration["ProductService:BaseUrl"] ?? "http://productservice:8080";
client.BaseAddress = new Uri(baseUrl);
client.Timeout = TimeSpan.FromSeconds(10);
});

// 3. Configure MassTransit & RabbitMQ
builder.Services.AddMassTransit(x =>
{
    x.SetKebabCaseEndpointNameFormatter();
    x.AddConsumer<OrderService.Consumers.OrderUserRegisteredConsumer>();
    x.AddConsumer<OrderService.Consumers.OrderUserEmailUpdatedConsumer>();
    x.AddConsumer<OrderService.Consumers.OrderPaymentSucceededConsumer>();

    // Transactional Outbox Pattern
    // Event is saved in the DB within the same Transaction as Order â†’ never losing an Event
    // Background Worker automatically moves the Event from the DB to RabbitMQ afterwards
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

        cfg.ConfigureEndpoints(context);
    });
});



// Global Exception Handler + 404 Fallback (focused in CommonService)
builder.Services.AddCommonApiServices();

builder.Services.AddControllers(options =>
{
  // Automatically wrap every response in the standard ApiResponse<T>
    options.Filters.Add<CommonService.Filters.FormatResponseFilter>();
    options.Filters.Add<CommonService.Filters.RequiresPermissionFilter>();
})
.AddJsonOptions(options =>
{
    // Allows enum serialization/deserialization by string name ("New", "Processing"...)
    // instead of the default integer (0, 1, 2...) of System.Text.Json
    options.JsonSerializerOptions.Converters.Add(
        new System.Text.Json.Serialization.JsonStringEnumConverter()
    );
});

builder.Services.AddCommonRedisCache(builder.Configuration, "MicroserviceShop_Order_");
builder.Services.AddPermissionCache(builder.Configuration);
builder.Services.AddCommonJwtAuthentication(builder.Configuration);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCommonErrorHandling("OrderService");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Automatically apply Migration on startup (Dev only or use cautiously in Prod)
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
    if (dbContext.Database.GetPendingMigrations().Any())
    {
        dbContext.Database.Migrate();
    }
}

app.Run();
