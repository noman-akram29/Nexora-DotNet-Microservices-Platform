using CommonService.Interfaces;

namespace CommonService.Events;

/// <summary>
/// Emitted by PaymentService when a payment attempt fails.
/// </summary>
public class PaymentFailedEvent : IEvent
{
    public Guid OrderId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime ProcessedAt { get; set; }
}
