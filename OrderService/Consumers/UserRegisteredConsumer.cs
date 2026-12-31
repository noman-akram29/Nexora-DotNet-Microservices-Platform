using CommonService.Events;
using MassTransit;
using OrderService.Data;
using OrderService.Models;

namespace OrderService.Consumers;

// Give a unique name so that RabbitMQ creates a separate queue, not competing for events with CustomerService
public class OrderUserRegisteredConsumer : IConsumer<UserRegisteredEvent>
{
    private static readonly Action<ILogger, string, Guid, Exception?> UserRegisteredMessage =
        LoggerMessage.Define<string, Guid>(
            LogLevel.Information,
            new EventId(1, nameof(UserRegisteredMessage)),
            "[OrderService]Received UserRegistered message for: {Email} (ID: {UserId})");
    private static readonly Action<ILogger, string, Exception?> ExistingProfile =
        LoggerMessage.Define<string>(
            LogLevel.Warning,
            new EventId(2, nameof(ExistingProfile)),
            "[OrderService] CustomerProfile {Email} Already exists! Skipping creation.");
    private static readonly Action<ILogger, string, Exception?> ProfileSaved =
        LoggerMessage.Define<string>(
            LogLevel.Information,
            new EventId(3, nameof(ProfileSaved)),
            "[OrderService] Successfully saved a copy for {Email}");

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
        UserRegisteredMessage(_logger, msg.Email, msg.UserId, null);

        // Check if it already exists (Idempotency)
        var existing = await _dbContext.CustomerProfiles.FindAsync(msg.UserId);
        if (existing != null)
        {
            ExistingProfile(_logger, msg.Email, null);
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

        ProfileSaved(_logger, msg.Email, null);
    }
}

