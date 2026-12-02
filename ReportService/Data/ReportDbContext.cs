using Microsoft.EntityFrameworkCore;
using ReportService.Models;
using ReportService.Utils.Enum;

namespace ReportService.Data;

public class ReportDbContext : DbContext
{
    public ReportDbContext(DbContextOptions<ReportDbContext> options) : base(options) { }

    public DbSet<RevenueReport> RevenueReports => Set<RevenueReport>();
    public DbSet<ProductStockSnapshot> ProductStockSnapshots => Set<ProductStockSnapshot>();
    public DbSet<ProcessedOrder> ProcessedOrders => Set<ProcessedOrder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<RevenueReport>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Period, e.PeriodLabel }).IsUnique();
            entity.HasIndex(e => e.Period);
            entity.Property(e => e.TotalRevenue).HasPrecision(18, 2);
            entity.Property(e => e.TotalCost).HasPrecision(18, 2);
            entity.Property(e => e.Period).HasConversion<short>();
            entity.Ignore(e => e.GrossProfit);
        });

        modelBuilder.Entity<ProductStockSnapshot>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.ProductId).IsUnique();
            entity.HasIndex(e => e.StockQuantity);
            entity.HasIndex(e => e.SoldLast30Days);
            entity.HasIndex(e => e.LastSoldAt);
            entity.HasIndex(e => new { e.StockQuantity, e.LowStockThreshold });
            entity.Ignore(e => e.IsLowStock);
        });

        modelBuilder.Entity<ProcessedOrder>(entity =>
        {
            entity.HasKey(e => e.OrderId);
            entity.Property(e => e.CompletedAt).IsRequired();
        });
    }
}
