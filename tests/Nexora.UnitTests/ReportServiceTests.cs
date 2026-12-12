using CommonService.Specifications;
using Microsoft.EntityFrameworkCore;
using Moq;
using ReportService.Data;
using ReportService.Models;
using ReportService.Models.Request;
using ReportService.Repository.Interface;
using ReportService.Services;
using ReportService.Utils.Enum;
using Xunit;

namespace Nexora.UnitTests;

public class ReportServiceTests
{
    [Fact]
    public async Task GetPagedRevenueAsync_MapsGrossProfitAndPagination()
    {
        var report = new RevenueReport
        {
            Period = ReportPeriod.Monthly, PeriodLabel = "2026-11",
            TotalRevenue = 1200m, TotalCost = 700m, TotalOrders = 12, TotalItemsSold = 30
        };
        var revenue = new Mock<IRevenueReportRepository>();
        revenue.Setup(x => x.ListAsync(It.IsAny<ISpecification<RevenueReport>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<RevenueReport> { report });
        revenue.Setup(x => x.CountAsync(It.IsAny<ISpecification<RevenueReport>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(21);
        var service = CreateService(revenue.Object, Mock.Of<IStockSnapshotRepository>());

        var result = await service.GetPagedRevenueAsync(new RevenueReportFilterRequest { Period = ReportPeriod.Monthly, PageNumber = 2, PageSize = 10 });

        var item = Assert.Single(result.Result!);
        Assert.Equal(500m, item.GrossProfit);
        Assert.Equal("Monthly", item.Period);
        Assert.Equal("2026-11", item.PeriodLabel);
        Assert.Equal(2, result.Meta!.Page);
        Assert.Equal(10, result.Meta.PageSize);
        Assert.Equal(21, result.Meta.Total);
        Assert.Equal(3, result.Meta.Pages);
    }

    [Fact]
    public async Task GetPagedStockSnapshotsAsync_ComputesLowStockAndMapsProductFields()
    {
        var snapshot = new ProductStockSnapshot
        {
            ProductId = Guid.NewGuid(), ProductName = "Oxford Shirt", SKU = "OX-01",
            CategoryName = "Shirts", StockQuantity = 3, LowStockThreshold = 5, SoldLast30Days = 18
        };
        var stock = new Mock<IStockSnapshotRepository>();
        stock.Setup(x => x.ListAsync(It.IsAny<ISpecification<ProductStockSnapshot>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ProductStockSnapshot> { snapshot });
        stock.Setup(x => x.CountAsync(It.IsAny<ISpecification<ProductStockSnapshot>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        var service = CreateService(Mock.Of<IRevenueReportRepository>(), stock.Object);

        var result = await service.GetPagedStockSnapshotsAsync(new StockSnapshotFilterRequest());

        var item = Assert.Single(result.Result!);
        Assert.True(item.IsLowStock);
        Assert.Equal("Oxford Shirt", item.ProductName);
        Assert.Equal("OX-01", item.SKU);
        Assert.Equal(18, item.SoldLast30Days);
    }

    [Fact]
    public async Task GetPagedStockSnapshotsAsync_AtThreshold_IsLowStock()
    {
        var snapshot = new ProductStockSnapshot { StockQuantity = 5, LowStockThreshold = 5 };
        var stock = new Mock<IStockSnapshotRepository>();
        stock.Setup(x => x.ListAsync(It.IsAny<ISpecification<ProductStockSnapshot>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ProductStockSnapshot> { snapshot });
        stock.Setup(x => x.CountAsync(It.IsAny<ISpecification<ProductStockSnapshot>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        var service = CreateService(Mock.Of<IRevenueReportRepository>(), stock.Object);

        var result = await service.GetPagedStockSnapshotsAsync(new StockSnapshotFilterRequest());

        Assert.True(Assert.Single(result.Result!).IsLowStock);
    }

    [Fact]
    public async Task GetDashboardSummaryAsync_ReturnsRevenueLowStockAndTopFive()
    {
        var options = new DbContextOptionsBuilder<ReportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new ReportDbContext(options);
        var now = DateTime.UtcNow;
        db.RevenueReports.AddRange(
            new RevenueReport { Period = ReportPeriod.Daily, PeriodLabel = now.ToString("yyyy-MM-dd"), TotalRevenue = 125m, TotalOrders = 4 },
            new RevenueReport { Period = ReportPeriod.Monthly, PeriodLabel = now.ToString("yyyy-MM"), TotalRevenue = 900m });
        for (var i = 1; i <= 7; i++)
            db.ProductStockSnapshots.Add(new ProductStockSnapshot
            {
                ProductId = Guid.NewGuid(), ProductName = $"Product {i}",
                StockQuantity = i, LowStockThreshold = 3, SoldLast30Days = i * 10
            });
        await db.SaveChangesAsync();
        var service = CreateService(Mock.Of<IRevenueReportRepository>(), Mock.Of<IStockSnapshotRepository>(), db);

        var result = await service.GetDashboardSummaryAsync();

        Assert.Equal(125m, result.TodayRevenue);
        Assert.Equal(900m, result.ThisMonthRevenue);
        Assert.Equal(4, result.TodayOrders);
        Assert.Equal(3, result.LowStockProductCount);
        Assert.Equal(5, result.TopSellingProducts.Count);
        Assert.Equal("Product 7", result.TopSellingProducts[0].ProductName);
    }

    [Fact]
    public async Task GetDashboardSummaryAsync_WhenNoReportsExist_ReturnsZeroRevenue()
    {
        var options = new DbContextOptionsBuilder<ReportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new ReportDbContext(options);
        var service = CreateService(Mock.Of<IRevenueReportRepository>(), Mock.Of<IStockSnapshotRepository>(), db);

        var result = await service.GetDashboardSummaryAsync();

        Assert.Equal(0m, result.TodayRevenue);
        Assert.Equal(0m, result.ThisMonthRevenue);
        Assert.Equal(0, result.TodayOrders);
        Assert.Empty(result.TopSellingProducts);
    }

    private static ReportServiceImpl CreateService(
        IRevenueReportRepository revenue,
        IStockSnapshotRepository stock,
        ReportDbContext? db = null)
    {
        db ??= new ReportDbContext(new DbContextOptionsBuilder<ReportDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        return new ReportServiceImpl(revenue, stock, db);
    }
}
