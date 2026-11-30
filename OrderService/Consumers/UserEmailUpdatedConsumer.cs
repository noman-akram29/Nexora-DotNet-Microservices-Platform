using CommonService.Events;
using MassTransit;
using OrderService.Data;

namespace OrderService.Consumers;

// Give a unique name so that RabbitMQ creates a separate queue, not competing for events with CustomerService
public class OrderUserEmailUpdatedConsumer : IConsumer<UserEmailUpdatedEvent>
{
    private readonly OrderDbContext _dbContext;
    private readonly ILogger<OrderUserEmailUpdatedConsumer> _logger;

    public OrderUserEmailUpdatedConsumer(OrderDbContext dbContext, ILogger<OrderUserEmailUpdatedConsumer> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<UserEmailUpdatedEvent> context)
    {
        var msg = context.Message;
        _logger.LogInformation($"[OrderService] Received event UserEmailUpdated. ID: {msg.UserId} -> {msg.NewEmail}");

        var profile = await _dbContext.CustomerProfiles.FindAsync(msg.UserId);
        if (profile == null)
        {
            _logger.LogWarning($"[OrderService] Profile ID {msg.UserId} does not exist to update Email.");
            return;
        }

        profile.Email = msg.NewEmail;
        profile.LastUpdatedAt = msg.UpdatedAt;

        _dbContext.CustomerProfiles.Update(profile);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation($"[OrderService]Email COPY has been updated for User ID: {msg.UserId}");
    }
}
