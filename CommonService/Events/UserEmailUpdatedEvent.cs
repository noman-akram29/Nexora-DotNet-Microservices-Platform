using CommonService.Interfaces;

namespace CommonService.Events;

/// <summary>
/// Event published by AuthService when a user updates their email.
/// Other services (CustomerService, OrderService) consume this to sync redundant data.
/// </summary>
public class UserEmailUpdatedEvent : IEvent
{
    public Guid UserId { get; set; }
    public string NewEmail { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
    public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;
}
