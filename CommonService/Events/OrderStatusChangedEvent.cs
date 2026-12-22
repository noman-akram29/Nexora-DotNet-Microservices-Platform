using CommonService.Interfaces;

namespace CommonService.Events;

/// <summary>
/// Emitted by OrderService when an order status transitions.
/// Consumed by ProductService (inventory), CustomerService (totals/debt), and related projections.
/// </summary>
public class OrderStatusChangedEvent : IEvent
{
    public Guid OrderId { get; set; }
    public Guid? CustomerId { get; set; }
    public string OldStatus { get; set; } = string.Empty;
    public string NewStatus { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public List<OrderItemInfo> Items { get; set; } = new();
    public DateTime ProcessedAt { get; set; }
}
