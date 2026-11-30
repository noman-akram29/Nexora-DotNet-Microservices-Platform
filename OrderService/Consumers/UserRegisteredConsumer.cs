using CommonService.Events;
using MassTransit;
using OrderService.Data;
using OrderService.Models;

namespace OrderService.Consumers;

// Give a unique name so that RabbitMQ creates a separate queue, not competing for events with CustomerService
public class OrderUserRegisteredConsumer : IConsumer<UserRegisteredEvent>
{
    private readonly OrderDbContext _dbContext;
    private readonly ILogger<OrderUserRegisteredConsumer> _logger;

    public OrderUserRegisteredConsumer(OrderDbContext dbContext, ILogger<OrderUserRegisteredConsumer> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<UserRegisteredEvent> context)
    {
        var msg = context.Message;
        _logger.LogInformation($"[OrderService]Received UserRegistered message for: {msg.Email} (ID: {msg.UserId})");

        // Check if it already exists (Idempotency)
        var existing = await _dbContext.CustomerProfiles.FindAsync(msg.UserId);
        if (existing != null)
        {
            _logger.LogWarning($"[OrderService] CustomerProfile {msg.Email} Already exists! Skipping creation.");
            return;
        }

        // Create a copy
        var profile = new CustomerProfile
        {
            Id = msg.UserId,
            FullName = msg.Username,
            Email = msg.Email,
            LastUpdatedAt = DateTime.UtcNow
        };

        _dbContext.CustomerProfiles.Add(profile);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation($"[OrderService] Successfully saved a copy for {msg.Email}");
    }
}

