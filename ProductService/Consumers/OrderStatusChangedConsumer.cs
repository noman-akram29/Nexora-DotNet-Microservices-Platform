using CommonService.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using ProductService.Data;
using ProductService.Models;
using ProductService.Utils.Enum;

namespace ProductService.Consumers;

public class OrderStatusChangedConsumer : IConsumer<OrderStatusChangedEvent>
{
    private readonly ProductDbContext _db;
    private readonly ILogger<OrderStatusChangedConsumer> _logger;
    private readonly IPublishEndpoint _publishEndpoint;

    public OrderStatusChangedConsumer(
        ProductDbContext db,
        ILogger<OrderStatusChangedConsumer> logger,
        IPublishEndpoint publishEndpoint)
    {
        _db = db;
        _logger = logger;
        _publishEndpoint = publishEndpoint;
    }

    public async Task Consume(ConsumeContext<OrderStatusChangedEvent> context)
    {
        var msg = context.Message;

        if (msg.OrderId == Guid.Empty)
            throw new InvalidOperationException("OrderStatusChangedEvent has an empty OrderId.");

        if (msg.Items == null || msg.Items.Count == 0)
            throw new InvalidOperationException($"Order {msg.OrderId} has no inventory items.");

        var isSale = msg.OldStatus == "New" &&
                     (msg.NewStatus == "Processing" || msg.NewStatus == "Completed");

        var isCancellation = msg.NewStatus == "Cancelled";

        if (!isSale && !isCancellation)
            return;

        var quantities = msg.Items
            .GroupBy(x => x.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,
                Quantity = g.Sum(x => x.Quantity)
            })
            .ToList();

        if (quantities.Any(x => x.ProductId == Guid.Empty || x.Quantity <= 0))
            throw new InvalidOperationException($"Order {msg.OrderId} contains invalid inventory quantities.");

        await using var transaction = await _db.Database.BeginTransactionAsync();

        // Serialize all inventory processing for this order.
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({msg.OrderId.ToString()}, 0))");

        if (isSale)
        {
            var alreadyProcessed = await _db.InventoryTransactions.AnyAsync(
                x => x.ReferenceOrderId == msg.OrderId &&
                     x.Type == InventoryTransactionType.SaleOut);

            if (alreadyProcessed)
            {
                await transaction.CommitAsync();
                foreach (var item in quantities)
                    await PublishStockSnapshotAsync(item.ProductId);

                _logger.LogInformation(
                    "Inventory sale already processed for OrderId={OrderId}", msg.OrderId);
                return;
            }

            foreach (var item in quantities)
            {
                var product = await _db.Products
                    .SingleOrDefaultAsync(x => x.Id == item.ProductId && !x.IsDeleted)
                    ?? throw new InvalidOperationException(
                        $"Product {item.ProductId} not found for OrderId {msg.OrderId}.");

                if (product.StockQuantity < item.Quantity)
                    throw new InvalidOperationException(
                        $"Insufficient stock for '{product.Name}'. Available: {product.StockQuantity}, required: {item.Quantity}.");

                product.StockQuantity -= item.Quantity;
                product.UpdatedAt = DateTime.UtcNow;

                if (product.StockQuantity == 0)
                    product.Status = ProductStatus.OutOfStock;

                _db.InventoryTransactions.Add(new InventoryTransaction
                {
                    Id = Guid.NewGuid(),
                    ProductId = product.Id,
                    Type = InventoryTransactionType.SaleOut,
                    Quantity = item.Quantity,
                    StockAfter = product.StockQuantity,
                    ReferenceOrderId = msg.OrderId,
                    Note = $"Order {msg.OrderId} stock deduction",
                    CreatedAt = DateTime.UtcNow
                });
            }
        }
        else
        {
            // Restore only products that were actually deducted for this order.
            foreach (var item in quantities)
            {
                var saleExists = await _db.InventoryTransactions.AnyAsync(
                    x => x.ReferenceOrderId == msg.OrderId &&
                         x.ProductId == item.ProductId &&
                         x.Type == InventoryTransactionType.SaleOut);

                if (!saleExists)
                    continue;

                var returnExists = await _db.InventoryTransactions.AnyAsync(
                    x => x.ReferenceOrderId == msg.OrderId &&
                         x.ProductId == item.ProductId &&
                         x.Type == InventoryTransactionType.ReturnIn);

                if (returnExists)
                    continue;

                var sale = await _db.InventoryTransactions
                    .FirstAsync(x => x.ReferenceOrderId == msg.OrderId &&
                                     x.ProductId == item.ProductId &&
                                     x.Type == InventoryTransactionType.SaleOut);

                var product = await _db.Products
                    .SingleOrDefaultAsync(x => x.Id == item.ProductId)
                    ?? throw new InvalidOperationException(
                        $"Product {item.ProductId} not found while cancelling OrderId {msg.OrderId}.");

                var returnQuantity = sale.Quantity;

                product.StockQuantity = checked(product.StockQuantity + returnQuantity);
                product.UpdatedAt = DateTime.UtcNow;

                if (product.Status == ProductStatus.OutOfStock && product.StockQuantity > 0)
                    product.Status = ProductStatus.Active;

                _db.InventoryTransactions.Add(new InventoryTransaction
                {
                    Id = Guid.NewGuid(),
                    ProductId = product.Id,
                    Type = InventoryTransactionType.ReturnIn,
                    Quantity = returnQuantity,
                    StockAfter = product.StockQuantity,
                    ReferenceOrderId = msg.OrderId,
                    Note = $"Order {msg.OrderId} cancellation restock",
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        foreach (var item in quantities)
            await PublishStockSnapshotAsync(item.ProductId);

        _logger.LogInformation(
            "Inventory transaction completed for OrderId={OrderId}, OldStatus={OldStatus}, NewStatus={NewStatus}",
            msg.OrderId, msg.OldStatus, msg.NewStatus);
    }
    private async Task PublishStockSnapshotAsync(Guid productId)
    {
        var product = await _db.Products
            .Include(x => x.Category)
            .SingleOrDefaultAsync(x => x.Id == productId)
            ?? throw new InvalidOperationException(
                $"Product {productId} not found while publishing stock snapshot.");

        var cutoff = DateTime.UtcNow.AddDays(-30);

        var sales = await _db.InventoryTransactions
            .Where(x => x.ProductId == productId &&
                        x.Type == InventoryTransactionType.SaleOut &&
                        x.CreatedAt >= cutoff)
            .ToListAsync();

        await _publishEndpoint.Publish(new ProductStockChangedEvent
        {
            ProductId = product.Id,
            ProductName = product.Name,
            SKU = product.SKU,
            CategoryName = product.Category?.Name ?? string.Empty,
            StockQuantity = product.StockQuantity,
            LowStockThreshold = product.LowStockThreshold,
            SoldLast30Days = sales.Sum(x => x.Quantity),
            LastSoldAt = sales.Count > 0 ? sales.Max(x => x.CreatedAt) : null,
            ProcessedAt = DateTime.UtcNow
        });
    }
}
