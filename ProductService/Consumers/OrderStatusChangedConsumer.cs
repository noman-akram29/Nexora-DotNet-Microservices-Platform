using CommonService.Events;
using MassTransit;
using ProductService.Repository.Interface;

namespace ProductService.Consumers;

/// <summary>
/// Consumer receives the OrderStatusChangedEvent from OrderService.
/// When the order is confirmed (Processing/Completed) → deduct inventory.
/// When the order is cancelled (Cancelled) → return inventory.
/// </summary>
public class OrderStatusChangedConsumer : IConsumer<OrderStatusChangedEvent>
{
    private readonly IProductRepository _productRepo;
    private readonly ILogger<OrderStatusChangedConsumer> _logger;

    public OrderStatusChangedConsumer(IProductRepository productRepo, ILogger<OrderStatusChangedConsumer> logger)
    {
        _productRepo = productRepo;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<OrderStatusChangedEvent> context)
    {
        var msg = context.Message;
        _logger.LogInformation(
            "[ProductService] Nhận OrderStatusChangedEvent — OrderId: {OrderId}, {OldStatus} → {NewStatus}",
            msg.OrderId, msg.OldStatus, msg.NewStatus);

        // When the order changes to "Processing" or "Completed" → deduct from inventory
        if (msg.NewStatus == "Processing" || msg.NewStatus == "Completed")
        {
            if (msg.OldStatus == "New")
            {
                foreach (var item in msg.Items)
                {
                    try
                    {
                        await _productRepo.DecreaseStockAsync(item.ProductId, item.Quantity);
                        _logger.LogInformation(
                            "[ProductService] Subtract {Qty} from inventory ProductId={ProductId}",
                            item.Quantity, item.ProductId);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex,
                            "[ProductService] Error when deducting inventory ProductId={ProductId}", item.ProductId);
                    }
                }
            }
        }

        // When the order is cancelled → restock inventory
        // Only restock if the previous status was "Processing" (at that time inventory was deducted)
        // If OldStatus is "New" then inventory was NOT deducted → no need to restock
        if (msg.NewStatus == "Cancelled" &&
            msg.OldStatus == "Processing")
        {
            foreach (var item in msg.Items)
            {
                try
                {
                    await _productRepo.IncreaseStockAsync(item.ProductId, item.Quantity);
                    _logger.LogInformation(
                        "[ProductService] Return {Qty} to stock ProductId={ProductId}",
                        item.Quantity, item.ProductId);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex,
                        "[ProductService] Error when returning inventory ProductId={ProductId}", item.ProductId);
                }
            }
        }
    }
}
