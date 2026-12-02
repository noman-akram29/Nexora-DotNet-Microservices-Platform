namespace ReportService.Models;

public class ProcessedOrder
{
    public Guid OrderId { get; set; }
    public DateTime CompletedAt { get; set; }
}
