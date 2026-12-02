using MassTransit;
using NotificationService.Consumers;
using NotificationService.Services;
using NotificationService.Services.Interface;

var builder = WebApplication.CreateBuilder(args);

// Email Service
builder.Services.AddScoped<IEmailService, EmailService>();

// MassTransit & RabbitMQ
builder.Services.AddMassTransit(x =>
{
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

// Swagger (optional, only used to view information)
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.Run();
