using CommonService.Events;
using MassTransit;
using OrderService.Data;

namespace OrderService.Consumers;

// Give a unique name so that RabbitMQ creates a separate queue, not competing for events with CustomerService
public class OrderUserEmailUpdatedConsumer : IConsumer<UserEmailUpdatedEvent>
{
    private static readonly Action<ILogger, Guid, string, Exception?> EmailUpdateReceived =
        LoggerMessage.Define<Guid, string>(
            LogLevel.Information,
            new EventId(1, nameof(EmailUpdateReceived)),
            "[OrderService] Received event UserEmailUpdated. ID: {UserId} -> {NewEmail}");
    private static readonly Action<ILogger, Guid, Exception?> MissingProfile =
        LoggerMessage.Define<Guid>(
            LogLevel.Warning,
            new EventId(2, nameof(MissingProfile)),
            "[OrderService] Profile ID {UserId} does not exist to update Email.");
    private static readonly Action<ILogger, Guid, Exception?> EmailUpdated =
        LoggerMessage.Define<Guid>(
            LogLevel.Information,
            new EventId(3, nameof(EmailUpdated)),
            "[OrderService]Email COPY has been updated for User ID: {UserId}");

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
        EmailUpdateReceived(_logger, msg.UserId, msg.NewEmail, null);

        var profile = await _dbContext.CustomerProfiles.FindAsync(msg.UserId);
        if (profile == null)
        {
            MissingProfile(_logger, msg.UserId, null);
            return;
        }

        profile.Email = msg.NewEmail;
        profile.LastUpdatedAt = msg.UpdatedAt;

        _dbContext.CustomerProfiles.Update(profile);
        await _dbContext.SaveChangesAsync();

        EmailUpdated(_logger, msg.UserId, null);
    }
}
