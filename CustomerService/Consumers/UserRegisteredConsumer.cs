using CommonService.Events;
using CustomerService.Models;
using CustomerService.Repository.Interface;
using MassTransit;

namespace CustomerService.Consumers;

public class UserRegisteredConsumer : IConsumer<UserRegisteredEvent>
{
    private readonly ICustomerRepository _customerRepo;
    private readonly ILogger<UserRegisteredConsumer> _logger;

    public UserRegisteredConsumer(ICustomerRepository customerRepo, ILogger<UserRegisteredConsumer> logger)
    {
        _customerRepo = customerRepo;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<UserRegisteredEvent> context)
    {
        var msg = context.Message;
        _logger.LogInformation($"[CustomerService] Received event UserRegistered for User: {msg.Email} (ID: {msg.UserId})");

        var existing = await _customerRepo.GetByEmailAsync(msg.Email);
        if (existing != null)
        {
            _logger.LogWarning($"[CustomerService] Customer with email {msg.Email} already exists! Skipping creation.");
            return;
        }

        var customer = new Customer
        {
            Id        = msg.UserId, // Share ID with AppUser in AuthService
            FullName  = msg.Username,
            Email     = msg.Email,
            Phone     = "", // Update later
            Address   = "", // Update later
            CreatedAt = msg.RegisteredAt,
            UpdatedAt = msg.RegisteredAt
        };

        await _customerRepo.AddAsync(customer);
        await _customerRepo.SaveChangesAsync();

        _logger.LogInformation($"[CustomerService] Successfully created Customer profile for {msg.Email} (ID: {msg.UserId})");
    }
}
