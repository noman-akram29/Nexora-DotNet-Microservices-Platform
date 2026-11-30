using CommonService.Common;
using ReportService.Models.Request;
using ReportService.Models.Response;

namespace ReportService.Services.Interface;

public interface IReportService
{
    /// <summary>Get the list of revenue reports by period (paged)</summary>
    Task<ResultPaginationDto<RevenueReportResponse>> GetPagedRevenueAsync(RevenueReportFilterRequest filter);

    /// <summary>Get the inventory snapshot list (paginated)</summary>
    Task<ResultPaginationDto<StockSnapshotResponse>> GetPagedStockSnapshotsAsync(StockSnapshotFilterRequest filter);

   /// <summary>Quick overview for Dashboard (top-level KPI numbers)</summary>
    Task<DashboardSummaryResponse> GetDashboardSummaryAsync();
}
