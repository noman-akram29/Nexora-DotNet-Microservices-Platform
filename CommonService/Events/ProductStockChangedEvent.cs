using CommonService.Interfaces;

namespace CommonService.Events;

/// <summary>
/// Emitted by ProductService whenever the product inventory changes.
/// Consumed by: ReportService (updates inventory snapshot).
/// </summary>
public class ProductStockChangedEvent : IEvent
{
    public Guid ProductId { get; set; }
    public string ProductName  { get; set; } = string.Empty;
    public string SKU          { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;

    /// <summary>Current inventory after change</summary>
    public int StockQuantity     { get; set; }

    /// <summary>Out of stock warning threshold</summary>
    public int LowStockThreshold { get; set; }

    /// <summary>Number sold in the past 30 days — to update sales performance</summary>
    public int SoldLast30Days { get; set; }

    /// <summary>Last sales day</summary>
    public DateTime? LastSoldAt  { get; set; }
    public DateTime  ProcessedAt { get; set; }
}
