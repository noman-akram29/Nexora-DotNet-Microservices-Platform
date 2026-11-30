using ReportService.Utils.Enum;

namespace ReportService.Models;

/// <summary>
/// Revenue report aggregated by period — RevenueReports table.
/// Pre-aggregated by OrderCompletedConsumer. Read-only from the API side.
/// According to DB Analysis: 02.Database_Analysis.md Section 6.
/// </summary>
public class RevenueReport
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Time frame: Daily / Monthly / Yearly</summary>
    public ReportPeriod Period { get; set; }

    /// <summary>Period identifier label: "2025-01-15" (Daily), "2025-01" (Monthly), "2025" (Yearly)</summary>
    public string PeriodLabel { get; set; } = string.Empty;

    // ---------- Aggregate data ----------
    public decimal TotalRevenue   { get; set; }
    public decimal TotalCost      { get; set; }

    /// <summary>Gross profit — computed, not stored in DB</summary>
    public decimal GrossProfit => TotalRevenue - TotalCost;

    public int TotalOrders    { get; set; }
    public int TotalItemsSold { get; set; }

    public DateTime LastUpdatedAt { get; set; } = DateTime.UtcNow;
}
