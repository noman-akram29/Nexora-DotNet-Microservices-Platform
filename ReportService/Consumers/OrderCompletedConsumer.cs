using CommonService.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using ReportService.Data;
using ReportService.Models;
using ReportService.Utils.Enum;

namespace ReportService.Consumers;

public class OrderCompletedConsumer : IConsumer<OrderCompletedEvent>
{
    private readonly ReportDbContext _db;
    private readonly ILogger<OrderCompletedConsumer> _logger;

    public OrderCompletedConsumer(
        ReportDbContext db,
        ILogger<OrderCompletedConsumer> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<OrderCompletedEvent> context)
    {
        var msg = context.Message;

        if (msg.OrderId == Guid.Empty)
            throw new InvalidOperationException("OrderCompletedEvent has an empty OrderId.");

        if (msg.Items == null || msg.Items.Count == 0)
            throw new InvalidOperationException($"Completed order {msg.OrderId} has no items.");

        if (msg.Items.Any(x => x.Quantity <= 0 || x.UnitPrice < 0 || x.UnitCost < 0))
            throw new InvalidOperationException($"Completed order {msg.OrderId} contains invalid item values.");

        var completedAt = msg.CompletedAt.ToUniversalTime();
        var revenue = msg.Items.Sum(x => checked(x.Quantity * x.UnitPrice));
        var cost = msg.Items.Sum(x => checked(x.Quantity * x.UnitCost));
        var itemsSold = msg.Items.Sum(x => x.Quantity);

        var periods = new[]
        {
            (Period: ReportPeriod.Daily, Label: completedAt.ToString("yyyy-MM-dd")),
            (Period: ReportPeriod.Monthly, Label: completedAt.ToString("yyyy-MM")),
            (Period: ReportPeriod.Yearly, Label: completedAt.ToString("yyyy"))
        };

        await using var transaction = await _db.Database.BeginTransactionAsync();

        // Serialize duplicate delivery of this order.
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({msg.OrderId.ToString()}, 0))");

        if (await _db.ProcessedOrders.AnyAsync(x => x.OrderId == msg.OrderId))
        {
            await transaction.CommitAsync();
            _logger.LogInformation("Order {OrderId} was already included in revenue reports.", msg.OrderId);
            return;
        }

        // Serialize updates/creation for each shared period across different orders.
        foreach (var key in periods.Select(x => $"{(short)x.Period}:{x.Label}").OrderBy(x => x, StringComparer.Ordinal))
        {
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))");
        }

        foreach (var period in periods)
        {
            var report = await _db.RevenueReports.SingleOrDefaultAsync(
                x => x.Period == period.Period && x.PeriodLabel == period.Label);

            if (report == null)
            {
                report = new RevenueReport
                {
                    Id = Guid.NewGuid(),
                    Period = period.Period,
                    PeriodLabel = period.Label,
                    TotalRevenue = revenue,
                    TotalCost = cost,
                    TotalOrders = 1,
                    TotalItemsSold = itemsSold,
                    LastUpdatedAt = DateTime.UtcNow
                };

                _db.RevenueReports.Add(report);
            }
            else
            {
                report.TotalRevenue += revenue;
                report.TotalCost += cost;
                report.TotalOrders++;
                report.TotalItemsSold += itemsSold;
                report.LastUpdatedAt = DateTime.UtcNow;
            }
        }

        _db.ProcessedOrders.Add(new ProcessedOrder
        {
            OrderId = msg.OrderId,
            CompletedAt = completedAt
        });

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        _logger.LogInformation(
            "Revenue reports updated for OrderId={OrderId}, Revenue={Revenue}, Cost={Cost}, Items={Items}",
            msg.OrderId, revenue, cost, itemsSold);
    }
}
