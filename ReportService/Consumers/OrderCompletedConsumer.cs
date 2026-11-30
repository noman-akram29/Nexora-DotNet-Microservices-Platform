using MassTransit;
using ReportService.Data;
using ReportService.Models;
using ReportService.Repository.Interface;
using ReportService.Utils.Enum;
using CommonService.Events;

namespace ReportService.Consumers;

/// <summary>
/// Listen to OrderCompletedEvent from OrderService whenever Admin completes an order.
/// Accumulate into revenue reports by day, month, year.
/// </summary>
public class OrderCompletedConsumer : IConsumer<OrderCompletedEvent>
{
    private readonly IRevenueReportRepository _revenueRepo;

    public OrderCompletedConsumer(IRevenueReportRepository revenueRepo)
    {
        _revenueRepo = revenueRepo;
    }

    public async Task Consume(ConsumeContext<OrderCompletedEvent> context)
    {
        var msg     = context.Message;
        var dateNow = msg.CompletedAt.ToUniversalTime();

        // Calculate total revenue, costs, quantity from items in the event
        decimal totalRevenue = 0;
        decimal totalCost    = 0;
        int     itemsSold    = 0;

        foreach (var item in msg.Items)
        {
            totalRevenue += item.Quantity * item.UnitPrice;
            totalCost    += item.Quantity * item.UnitCost;
            itemsSold    += item.Quantity;
        }

        // Update (or create new) report for DAY, MONTH, YEAR simultaneously
        await UpsertReportAsync(ReportPeriod.Daily,   dateNow.ToString("yyyy-MM-dd"), totalRevenue, totalCost, itemsSold);
        await UpsertReportAsync(ReportPeriod.Monthly, dateNow.ToString("yyyy-MM"),   totalRevenue, totalCost, itemsSold);
        await UpsertReportAsync(ReportPeriod.Yearly,  dateNow.ToString("yyyy"),       totalRevenue, totalCost, itemsSold);
    }

    private async Task UpsertReportAsync(
        ReportPeriod period, string label,
        decimal revenue, decimal cost, int itemsSold)
    {
        var report = await _revenueRepo.GetByPeriodLabelAsync(label, period);

        if (report is null)
        {
           // First day/month/year with data → Create new
            report = new RevenueReport
            {
                Id             = Guid.NewGuid(),
                Period         = period,
                PeriodLabel    = label,
                TotalRevenue   = revenue,
                TotalCost      = cost,
                TotalOrders    = 1,
                TotalItemsSold = itemsSold,
                LastUpdatedAt  = DateTime.UtcNow,
            };
            await _revenueRepo.AddAsync(report);
        }
        else
        {
           // Accumulate into the existing record
            report.TotalRevenue   += revenue;
            report.TotalCost      += cost;
            report.TotalOrders    += 1;
            report.TotalItemsSold += itemsSold;
            report.LastUpdatedAt   = DateTime.UtcNow;
            _revenueRepo.Update(report);
        }

        await _revenueRepo.SaveChangesAsync();
    }
}
