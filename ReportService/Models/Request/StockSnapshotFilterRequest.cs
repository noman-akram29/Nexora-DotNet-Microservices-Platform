using System.ComponentModel.DataAnnotations;
namespace ReportService.Models.Request;

/// <summary>
/// Filter parameters + pagination for GET /api/reports/stock-snapshots
/// </summary>
public class StockSnapshotFilterRequest
{
    private int _pageSize = 20;
    private const int MaxPageSize = 100;

    [Range(1, int.MaxValue)]

    public int PageNumber { get; set; } = 1;

    [Range(1, int.MaxValue)]

    public int PageSize
    {
        get => _pageSize;
        set => _pageSize = (value > MaxPageSize) ? MaxPageSize : value;
    }

    /// <summary>Search by product name or SKU</summary>
    public string? SearchTerm { get; set; }

    /// <summary>Filter only items that are running out(StockQuantity &lt;= LowStockThreshold)</summary>
    public bool? LowStockOnly { get; set; }

    /// <summary>Category name</summary>
    public string? CategoryName { get; set; }

    public string? SortBy { get; set; } = "soldlast30days";
    public bool IsDescending { get; set; } = true;
}
