using CommonService.Interfaces;

namespace CommonService.Events;

/// <summary>
/// Emitted by PaymentService when a payment succeeds.
/// Consumed by OrderService (advance status) and CustomerService (clear COD debt).
/// </summary>
public class PaymentSucceededEvent : IEvent
{
    public Guid OrderId { get; set; }
    public Guid? CustomerId { get; set; }
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public string TransactionId { get; set; } = string.Empty;
    public DateTime ProcessedAt { get; set; }
}
