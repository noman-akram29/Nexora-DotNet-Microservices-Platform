using CommonService.Interfaces;

namespace CommonService.Events;

/// <summary>
/// Emitted by OrderService when Admin marks the order as "Completed".
/// Caught by: ReportService (to accumulate revenue).
/// </summary>
public class OrderCompletedEvent : IEvent
{
    public Guid OrderId    { get; set; }
    public Guid? CustomerId { get; set; }
    public DateTime CompletedAt  { get; set; }
    public DateTime ProcessedAt  { get; set; }

    /// <summary>List of products in the order — needed to calculate revenue and costs accurately</summary>
    public List<OrderItemInfo> Items { get; set; } = new();
}
