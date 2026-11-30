using System.ComponentModel.DataAnnotations;
using ReportService.Utils.Enum;

namespace ReportService.Models.Request;

/// <summary>
/// Filter parameters + pagination for GET /api/reports/revenue
/// </summary>
public class RevenueReportFilterRequest
{
    private int _pageSize = 30;
    private const int MaxPageSize = 100;

    [Range(1, int.MaxValue)]

    public int PageNumber { get; set; } = 1;

    [Range(1, int.MaxValue)]

    public int PageSize
    {
        get => _pageSize;
        set => _pageSize = (value > MaxPageSize) ? MaxPageSize : value;
    }

    /// <summary>Time dimension: 0=Daily, 1=Monthly, 2=Yearly</summary>
    public ReportPeriod Period { get; set; } = ReportPeriod.Daily;

    /// <summary>Filter time labels (e.g., "2025-01" for Monthly).</summary>
    public string? PeriodLabel { get; set; }

    public string? SortBy { get; set; } = "periodlabel";
    public bool IsDescending { get; set; } = true;
}
