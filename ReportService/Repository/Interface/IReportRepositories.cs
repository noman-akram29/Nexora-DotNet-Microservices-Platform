using CommonService.Repository;
using ReportService.Models;

namespace ReportService.Repository.Interface;

/// <summary>Repository for RevenueReport — inherits IGenericRepository.</summary>
public interface IRevenueReportRepository : IGenericRepository<RevenueReport>
{
    /// <summary>Locate the exact report row based on Period + PeriodLabel (for UPSERT).</summary>
    Task<RevenueReport?> GetByPeriodLabelAsync(string periodLabel, ReportService.Utils.Enum.ReportPeriod period);
}

/// <summary>Repository for ProductStockSnapshot — extends IGenericRepository.</summary>
public interface IStockSnapshotRepository : IGenericRepository<ProductStockSnapshot>
{
    /// <summary>Find a snapshot by ProductId (which is always unique).</summary>
    Task<ProductStockSnapshot?> GetByProductIdAsync(Guid productId);
}
