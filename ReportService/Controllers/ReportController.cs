using CommonService.Annotations;
using Microsoft.AspNetCore.Mvc;
using CommonService.Filters;
using ReportService.Models.Request;
using ReportService.Services.Interface;

namespace ReportService.Controllers;

[ApiController]
[Route("api/v1/reports")]
public class ReportController : ControllerBase
{
    private readonly IReportService _reportService;

    public ReportController(IReportService reportService)
    {
        _reportService = reportService;
    }

    [HttpGet]
    [RequiresPermission("GET", "/api/v1/reports")]
    [ApiMessage("Report Service is running")]
    public IActionResult Index() => Ok(new { Service = "ReportService", Status = "Running" });

   /// <summary>Dashboard KPI — revenue today, this month, top sellers, items running low</summary>
    [HttpGet("dashboard")]
    [RequiresPermission("GET", "/api/v1/reports/dashboard")]
    [ApiMessage("Dashboard overview retrieved successfully.")]
    public async Task<IActionResult> GetDashboard()
    {
        var result = await _reportService.GetDashboardSummaryAsync();
        return Ok(result);
    }

    /// <summary>List of revenue reports by period (Daily / Monthly / Yearly)</summary>
    [HttpGet("revenue")]
    [RequiresPermission("GET", "/api/v1/reports/revenue")]
    [ApiMessage("Revenue report retrieved successfully.")]
    public async Task<IActionResult> GetRevenue([FromQuery] RevenueReportFilterRequest filter)
    {
        var result = await _reportService.GetPagedRevenueAsync(filter);
        return Ok(result);
    }

    /// <summary>List of product inventory snapshots</summary>
    [HttpGet("stock-snapshots")]
    [RequiresPermission("GET", "/api/v1/reports/stock-snapshots")]
    [ApiMessage("Inventory snapshot retrieved successfully.")]
    public async Task<IActionResult> GetStockSnapshots([FromQuery] StockSnapshotFilterRequest filter)
    {
        var result = await _reportService.GetPagedStockSnapshotsAsync(filter);
        return Ok(result);
    }

    /// <summary>Items running low in stock (shortcut filter LowStockOnly=true)</summary>
    [HttpGet("stock-snapshots/low-stock")]
    [RequiresPermission("GET", "/api/v1/reports/stock-snapshots/low-stock")]
    [ApiMessage("Low-stock products retrieved successfully.")]
    public async Task<IActionResult> GetLowStock([FromQuery] int pageSize = 20)
    {
        var result = await _reportService.GetPagedStockSnapshotsAsync(
            new StockSnapshotFilterRequest { LowStockOnly = true, PageSize = pageSize, SortBy = "stockquantity", IsDescending = false });
        return Ok(result);
    }

    /// <summary>Top best-selling products in the last 30 days (shortcut sort SoldLast30Days DESC)</summary>
    [HttpGet("stock-snapshots/top-selling")]
    [RequiresPermission("GET", "/api/v1/reports/stock-snapshots/top-selling")]
    [ApiMessage("Top-selling products retrieved successfully.")]
    public async Task<IActionResult> GetTopSelling([FromQuery] int pageSize = 10)
    {
        var result = await _reportService.GetPagedStockSnapshotsAsync(
            new StockSnapshotFilterRequest { PageSize = pageSize, SortBy = "soldlast30days", IsDescending = true });
        return Ok(result);
    }
}
