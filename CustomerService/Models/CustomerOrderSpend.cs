namespace CustomerService.Models;

public class CustomerOrderSpend
{
    public Guid OrderId { get; set; }
    public Guid CustomerId { get; set; }
    public decimal Amount { get; set; }
    public bool IsCompleted { get; set; }
    public bool IsCancelled { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
