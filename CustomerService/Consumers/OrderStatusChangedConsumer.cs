using CommonService.Events;
using CustomerService.Data;
using MassTransit;

namespace CustomerService.Consumers;

/// <summary>
/// Listen to OrderStatusChangedEvent to update TotalSpent.
///
/// Flow when order → Completed:
/// TotalSpent += TotalAmount (always, regardless of COD or BankTransfer)
/// DebtAmount does NOT automatically change here — Admin manages debt manually via API.
///
/// Flow when order → Cancelled (from Completed):
/// TotalSpent -= TotalAmount (revert)
///
/// Reason for not automatically recording COD debt:
/// If PaymentSucceededEvent arrives before Completed → Consumer will not find Debt
/// → Race condition → DebtAmount incorrect. Simpler design: Admin records debt manually.
/// </summary>
public class CustomerOrderStatusChangedConsumer : IConsumer<OrderStatusChangedEvent>
{
    private readonly CustomerDbContext _dbContext;
    private readonly ILogger<CustomerOrderStatusChangedConsumer> _logger;

    public CustomerOrderStatusChangedConsumer(CustomerDbContext dbContext, ILogger<CustomerOrderStatusChangedConsumer> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<OrderStatusChangedEvent> context)
    {
        var ev = context.Message;

        _logger.LogInformation(
            "[CustomerService] Received OrderStatusChangedEvent — OrderId: {OrderId}, {OldStatus} → {NewStatus}",
            ev.OrderId, ev.OldStatus, ev.NewStatus);

        // No CustomerId → walk-in customer, no Customer record → ignore
        if (!ev.CustomerId.HasValue) return;

        var customer = await _dbContext.Customers.FindAsync(ev.CustomerId.Value);
        if (customer == null)
        {
            _logger.LogWarning("[CustomerService] Customer {CustomerId} not found", ev.CustomerId.Value);
            return;
        }

       // ── Order completed ──────────────────────────────────────
        if (ev.NewStatus == "Completed" && ev.OldStatus == "Processing")
        {
            customer.TotalSpent += ev.TotalAmount;
            customer.UpdatedAt = DateTime.UtcNow;

            _logger.LogInformation(
                "[CustomerService] TotalSpent += {Amount} for Customer {CustomerId}",
                ev.TotalAmount, customer.Id);
        }

        // ── Order canceled ──────────────────────────────────────────
        // Only undo TotalSpent if the order was Completed before
        else if (ev.NewStatus == "Cancelled" && ev.OldStatus == "Completed")
        {
            customer.TotalSpent = Math.Max(0, customer.TotalSpent - ev.TotalAmount);
            customer.UpdatedAt = DateTime.UtcNow;

            _logger.LogInformation(
                "[CustomerService] Undo TotalSpent -{Amount} for Customer {CustomerId}",
                ev.TotalAmount, customer.Id);

            // Note: DebtAmount does NOT automatically revert here.
            // If the customer has debt related to this order, Admin manually handles it via the API.
        }

        await _dbContext.SaveChangesAsync();
    }
}
