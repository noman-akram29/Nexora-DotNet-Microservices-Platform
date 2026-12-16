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

        // The user ID is the cross-service identity key. Check it first so
        // repeated outbox deliveries (including bootstrap repair events) are safe.
        var existingById = await _customerRepo.GetByIdAsync(msg.UserId);
        if (existingById != null)
        {
            _logger.LogInformation(
                "[CustomerService] Profile already exists for User ID {UserId}; duplicate event ignored.",
                msg.UserId);
            return;
        }

        // Never attach an existing customer's email to a different AuthService ID.
        var existingByEmail = await _customerRepo.GetByEmailAsync(msg.Email);
        if (existingByEmail != null)
        {
            _logger.LogError(
                "[CustomerService] Cannot provision User ID {UserId}: email {Email} is already linked to Customer ID {CustomerId}.",
                msg.UserId, msg.Email, existingByEmail.Id);
            throw new InvalidOperationException(
                $"Cannot provision User ID {msg.UserId}: email {msg.Email} is already linked to Customer ID {existingByEmail.Id}.");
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
