using CommonService.Events;
using CustomerService.Data;
using CustomerService.Models;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace CustomerService.Consumers;

public class CustomerOrderStatusChangedConsumer : IConsumer<OrderStatusChangedEvent>
{
    private readonly CustomerDbContext _dbContext;
    private readonly ILogger<CustomerOrderStatusChangedConsumer> _logger;

    public CustomerOrderStatusChangedConsumer(
        CustomerDbContext dbContext,
        ILogger<CustomerOrderStatusChangedConsumer> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<OrderStatusChangedEvent> context)
    {
        var ev = context.Message;

        if (ev.OrderId == Guid.Empty)
            throw new InvalidOperationException("OrderStatusChangedEvent has an empty OrderId.");

        if (!ev.CustomerId.HasValue)
            return;

        if (ev.TotalAmount < 0)
            throw new InvalidOperationException($"Order {ev.OrderId} has a negative TotalAmount.");

        await using var transaction = await _dbContext.Database.BeginTransactionAsync();

        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({ev.OrderId.ToString()}, 0))");

        var ledger = await _dbContext.CustomerOrderSpends
            .SingleOrDefaultAsync(x => x.OrderId == ev.OrderId);

        if (ev.NewStatus == "Completed" && ev.OldStatus == "Processing")
        {
            // A cancellation tombstone prevents a delayed completion from adding spend.
            if (ledger == null)
            {
                var customer = await _dbContext.Customers
                    .SingleOrDefaultAsync(x => x.Id == ev.CustomerId.Value);

                if (customer == null)
                    throw new InvalidOperationException(
                        $"Customer {ev.CustomerId.Value} was not found for order {ev.OrderId}.");

                customer.TotalSpent += ev.TotalAmount;
                customer.UpdatedAt = DateTime.UtcNow;

                ledger = new CustomerOrderSpend
                {
                    OrderId = ev.OrderId,
                    CustomerId = ev.CustomerId.Value,
                    Amount = ev.TotalAmount,
                    IsCompleted = true,
                    IsCancelled = false,
                    UpdatedAt = DateTime.UtcNow
                };

                _dbContext.CustomerOrderSpends.Add(ledger);
            }
        }
        else if (ev.NewStatus == "Cancelled")
        {
            if (ledger == null)
            {
                // Record cancellation even if its event arrives before completion.
                ledger = new CustomerOrderSpend
                {
                    OrderId = ev.OrderId,
                    CustomerId = ev.CustomerId.Value,
                    Amount = ev.TotalAmount,
                    IsCompleted = false,
                    IsCancelled = true,
                    UpdatedAt = DateTime.UtcNow
                };

                _dbContext.CustomerOrderSpends.Add(ledger);
            }
            else if (ledger.IsCompleted && !ledger.IsCancelled)
            {
                var customer = await _dbContext.Customers
                    .SingleOrDefaultAsync(x => x.Id == ledger.CustomerId);

                if (customer == null)
                    throw new InvalidOperationException(
                        $"Customer {ledger.CustomerId} was not found while reversing order {ev.OrderId}.");

                customer.TotalSpent = Math.Max(0, customer.TotalSpent - ledger.Amount);
                customer.UpdatedAt = DateTime.UtcNow;

                ledger.IsCompleted = false;
                ledger.IsCancelled = true;
                ledger.UpdatedAt = DateTime.UtcNow;
            }
        }

        await _dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        _logger.LogInformation(
            "[CustomerService] Processed order status event. OrderId: {OrderId}, {OldStatus} -> {NewStatus}",
            ev.OrderId, ev.OldStatus, ev.NewStatus);
    }
}
