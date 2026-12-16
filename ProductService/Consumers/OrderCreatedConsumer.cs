
using CommonService.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using ProductService.Data;
using ProductService.Models;
using ProductService.Utils.Enum;

namespace ProductService.Consumers;

/// <summary>
/// Deducts stock as soon as an order is created (closes the TOCTOU window between
/// OrderService's HTTP stock check and a later status change). Idempotent via
/// InventoryTransactions.ReferenceOrderId + SaleOut. Cancellation still restores
/// stock in OrderStatusChangedConsumer.
/// Stock events are persisted through the EF bus outbox in the same transaction
/// as inventory changes.
/// </summary>
public class OrderCreatedConsumer : IConsumer<OrderCreatedEvent>
{
    private readonly ProductDbContext _db;
    private readonly ILogger<OrderCreatedConsumer> _logger;
    private readonly IPublishEndpoint _publishEndpoint;

    public OrderCreatedConsumer(
        ProductDbContext db,
        ILogger<OrderCreatedConsumer> logger,
        IPublishEndpoint publishEndpoint)
    {
        _db = db;
        _logger = logger;
        _publishEndpoint = publishEndpoint;
    }

    public async Task Consume(ConsumeContext<OrderCreatedEvent> context)
    {
        var msg = context.Message;

        if (msg.OrderId == Guid.Empty)
            throw new InvalidOperationException("OrderCreatedEvent has an empty OrderId.");

        if (msg.Items == null || msg.Items.Count == 0)
            throw new InvalidOperationException($"Order {msg.OrderId} has no inventory items.");

        var quantities = msg.Items
            .GroupBy(x => x.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,
                Quantity = g.Sum(x => x.Quantity),
                ProductName = g.First().ProductName
            })
            .ToList();

        if (quantities.Any(x => x.ProductId == Guid.Empty || x.Quantity <= 0))
            throw new InvalidOperationException(
                $"Order {msg.OrderId} contains invalid inventory quantities.");

        await using var transaction = await _db.Database.BeginTransactionAsync();

        // Serialize inventory processing for this order (same lock key as status consumer).
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({msg.OrderId.ToString()}, 0))");

        var alreadyProcessed = await _db.InventoryTransactions.AnyAsync(
            x => x.ReferenceOrderId == msg.OrderId &&
                 x.Type == InventoryTransactionType.SaleOut);

        if (alreadyProcessed)
        {
            // Re-publish snapshots through the bus outbox before committing.
            // This also makes retries safe if the original event dispatch failed.
            foreach (var item in quantities)
                await PublishStockSnapshotAsync(item.ProductId);

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            _logger.LogInformation(
                "Inventory sale already processed for OrderId={OrderId} (OrderCreated)",
                msg.OrderId);

            return;
        }

        foreach (var item in quantities)
        {
            var product = await _db.Products
                .SingleOrDefaultAsync(x => x.Id == item.ProductId)
                ?? throw new InvalidOperationException(
                    $"Product {item.ProductId} not found while deducting stock for order {msg.OrderId}.");

            if (product.IsDeleted)
                throw new InvalidOperationException(
                    $"Product '{product.Name}' is deleted and cannot fulfill order {msg.OrderId}.");

            if (product.StockQuantity < item.Quantity)
                throw new InvalidOperationException(
                    $"Insufficient stock for product '{product.Name}' on order {msg.OrderId}. " +
                    $"Available={product.StockQuantity}, requested={item.Quantity}.");

            product.StockQuantity = checked(product.StockQuantity - item.Quantity);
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
                Note = $"Order {msg.OrderId} created — stock reserved/deducted",
                CreatedAt = DateTime.UtcNow
            });
        }

        // Queue stock events before SaveChanges/Commit. MassTransit EF bus outbox
        // stores these messages in ProductDbContext's transaction alongside inventory.
        foreach (var item in quantities)
            await PublishStockSnapshotAsync(item.ProductId);

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        _logger.LogInformation(
            "Inventory deducted on OrderCreated for OrderId={OrderId}, lines={LineCount}",
            msg.OrderId,
            quantities.Count);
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
