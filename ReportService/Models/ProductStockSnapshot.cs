namespace ReportService.Models;

/// <summary>
/// Inventory snapshot and sales performance of each product.
/// Updated by ProductStockChangedConsumer whenever inventory changes.
/// According to DB Analysis: 02.Database_Analysis.md Section 6.
/// </summary>
public class ProductStockSnapshot
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Unique — points to Product in ProductService (not a hard FK).</summary>
    public Guid ProductId { get; set; }

    // ---------- Product information (cached to avoid HTTP calls) ----------
    public string ProductName  { get; set; } = string.Empty;
    public string SKU          { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;

    // ---------- Inventory----------
    public int StockQuantity     { get; set; }
    public int LowStockThreshold { get; set; }

    /// <summary>Computed: not stored in DB — recalculated each time it is read</summary>
    public bool IsLowStock => StockQuantity <= LowStockThreshold;

    // ---------- Sales performance ----------
    /// <summary>Number of sales in the past 30 days — to rank best-selling items</summary>
    public int SoldLast30Days { get; set; }

    /// <summary>Last sale date — null if never sold</summary>
    public DateTime? LastSoldAt { get; set; }

    public DateTime LastUpdatedAt { get; set; } = DateTime.UtcNow;
}
