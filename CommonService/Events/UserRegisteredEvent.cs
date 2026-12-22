using CommonService.Interfaces;

namespace CommonService.Events;

/// <summary>
/// Event published by AuthService when a new user registers.
/// CustomerService (and OrderService profile projections) consume this to create linked profiles.
/// </summary>
public class UserRegisteredEvent : IEvent
{
    public Guid UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public DateTime RegisteredAt { get; set; }
    public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;
}
