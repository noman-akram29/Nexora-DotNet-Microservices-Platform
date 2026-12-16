using MassTransit;
using Microsoft.EntityFrameworkCore;
using ReportService.Data;
using ReportService.Models;
using CommonService.Events;

namespace ReportService.Consumers;

/// <summary>
/// Handle ProductStockChangedEvent from ProductService whenever the stock changes.
/// UPSERT into the ProductStockSnapshots table.
/// </summary>
public class ProductStockChangedConsumer : IConsumer<ProductStockChangedEvent>
{
    private readonly ReportDbContext _dbContext;

    public ProductStockChangedConsumer(ReportDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task Consume(ConsumeContext<ProductStockChangedEvent> context)
    {
        var msg = context.Message;

        if (msg.ProductId == Guid.Empty || msg.ProcessedAt == default)
            throw new InvalidOperationException(
                "ProductStockChangedEvent has an invalid ProductId or ProcessedAt.");

        var eventTime = msg.ProcessedAt.Kind == DateTimeKind.Utc
            ? msg.ProcessedAt
            : msg.ProcessedAt.ToUniversalTime();

        await using var transaction = await _dbContext.Database.BeginTransactionAsync();

        // Serialize updates for this product and prevent older events overwriting newer state.
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({msg.ProductId.ToString()}, 0))");

        var snapshot = await _dbContext.ProductStockSnapshots
            .FirstOrDefaultAsync(s => s.ProductId == msg.ProductId);

        if (snapshot is not null && snapshot.LastUpdatedAt >= eventTime)
        {
            await transaction.CommitAsync();
            return;
        }

        if (snapshot is null)
        {
            snapshot = new ProductStockSnapshot
            {
                Id                = Guid.NewGuid(),
                ProductId         = msg.ProductId,
                ProductName       = msg.ProductName,
                SKU               = msg.SKU,
                CategoryName      = msg.CategoryName,
                StockQuantity     = msg.StockQuantity,
                LowStockThreshold = msg.LowStockThreshold,
                SoldLast30Days    = msg.SoldLast30Days,
                LastSoldAt        = msg.LastSoldAt,
                LastUpdatedAt     = eventTime,
            };
            _dbContext.ProductStockSnapshots.Add(snapshot);
        }
        else
        {
            snapshot.ProductName       = msg.ProductName;
            snapshot.SKU               = msg.SKU;
            snapshot.CategoryName      = msg.CategoryName;
            snapshot.StockQuantity     = msg.StockQuantity;
            snapshot.LowStockThreshold = msg.LowStockThreshold;
            snapshot.SoldLast30Days    = msg.SoldLast30Days;
            snapshot.LastSoldAt        = msg.LastSoldAt;
            snapshot.LastUpdatedAt     = eventTime;
        }

        await _dbContext.SaveChangesAsync();
        await transaction.CommitAsync();
    }
}