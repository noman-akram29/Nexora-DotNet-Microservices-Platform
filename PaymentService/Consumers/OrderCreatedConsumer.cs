using MassTransit;
using PaymentService.Data;
using PaymentService.Models;
using PaymentService.Utils.Enum;
using CommonService.Events;

namespace PaymentService.Consumers;

/// <summary>
/// Listen to the OrderCreatedEvent from OrderService.
/// Create a PaymentTransaction record with Pending status for the new order.
/// </summary>
public class OrderCreatedConsumer : IConsumer<OrderCreatedEvent>
{
    private readonly PaymentDbContext _dbContext;

    public OrderCreatedConsumer(PaymentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task Consume(ConsumeContext<OrderCreatedEvent> context)
    {
        var msg = context.Message;

        // Idempotency: avoid creating duplicates if the Consumer receives the Event twice
        var alreadyExists = _dbContext.PaymentTransactions
            .Any(t => t.OrderId == msg.OrderId);

        if (alreadyExists) return;

       // PaymentMethod in Event is a string ("COD", "BankTransfer", "VNPay", "Momo")
        Enum.TryParse<PaymentMethod>(msg.PaymentMethod, ignoreCase: true, out var method);

        var transaction = new PaymentTransaction
        {
            Id         = Guid.NewGuid(),
            OrderId    = msg.OrderId,
            CustomerId = msg.CustomerId,
            Amount     = msg.TotalAmount,
            Method     = method,
            Status     = PaymentStatus.Pending,
            CreatedAt  = DateTime.UtcNow,
        };

        _dbContext.PaymentTransactions.Add(transaction);
        await _dbContext.SaveChangesAsync();
    }
}

