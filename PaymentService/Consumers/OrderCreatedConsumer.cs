using CommonService.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using PaymentService.Data;
using PaymentService.Models;
using PaymentService.Utils.Enum;

namespace PaymentService.Consumers;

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

        if (msg.OrderId == Guid.Empty)
            throw new InvalidOperationException("OrderCreatedEvent has an empty OrderId.");

        if (msg.TotalAmount < 0)
            throw new InvalidOperationException($"Order {msg.OrderId} has a negative payment amount.");

        if (!Enum.TryParse<PaymentMethod>(
                msg.PaymentMethod, true, out var method) ||
            !Enum.IsDefined(typeof(PaymentMethod), method))
        {
            throw new InvalidOperationException(
                $"Invalid payment method received for order {msg.OrderId}.");
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync();

        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({msg.OrderId.ToString()}, 0))");

        var alreadyExists = await _dbContext.PaymentTransactions
            .AnyAsync(t => t.OrderId == msg.OrderId);

        if (alreadyExists)
        {
            await transaction.CommitAsync();
            return;
        }

        var payment = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            OrderId = msg.OrderId,
            CustomerId = msg.CustomerId,
            Amount = msg.TotalAmount,
            Method = method,
            Status = PaymentStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.PaymentTransactions.Add(payment);
        await _dbContext.SaveChangesAsync();
        await transaction.CommitAsync();
    }
}
