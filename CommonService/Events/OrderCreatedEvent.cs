using CommonService.Interfaces;

namespace CommonService.Events;

/// <summary>
/// Emitted by OrderService when a new order is persisted.
/// Consumed by PaymentService (create pending payment) and ProductService (deduct stock).
/// </summary>
public class OrderCreatedEvent : IEvent
{
    public Guid OrderId { get; set; }
    public Guid? CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public decimal SubTotal { get; set; }
    public decimal ShippingFee { get; set; }
    public decimal TotalAmount { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public List<OrderItemInfo> Items { get; set; } = new();
    public DateTime ProcessedAt { get; set; }
}

public class OrderItemInfo
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal UnitCost { get; set; }
}
