namespace ReportService.Models.Response;

/// <summary>Overall KPI indicators for the Admin Dashboard.</summary>
public class DashboardSummaryResponse
{
    /// <summary>Today's total revenue</summary>
    public decimal TodayRevenue { get; set; }

    /// <summary>Total revenue this month</summary>
    public decimal ThisMonthRevenue { get; set; }

    /// <summary>Today's orders</summary>
    public int TodayOrders { get; set; }

    /// <summary>Number of products running out of stock</summary>
    public int LowStockProductCount { get; set; }

    /// <summary>Top 5 best-selling products in the past 30 days</summary>
    public List<StockSnapshotResponse> TopSellingProducts { get; set; } = new();
}
