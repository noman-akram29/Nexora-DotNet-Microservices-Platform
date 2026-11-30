using CustomerService.Utils.Enum;

namespace CustomerService.Models;

public class Customer
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;

    /// <summary>Customer avatar image URL (stored from MinIO). Nullable — not required.</summary>
    public string? AvatarUrl { get; set; }

    public CustomerStatus Status { get; set; } = CustomerStatus.Active;

   /// <summary>Total accumulated spending (updated when an order is completed)</summary>
    public decimal TotalSpent { get; set; } = 0;

    /// <summary>Current debt (positive = owes, 0 = no debt)</summary>
    public decimal DebtAmount { get; set; } = 0;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    /// <summary>Soft delete flag</summary>
    public bool IsDeleted { get; set; } = false;

    // ─── Navigation ───────────────────────────────────────────
    /// <summary>The complete debt transaction history of this customer.</summary>
    public ICollection<DebtTransaction> DebtTransactions { get; set; } = new List<DebtTransaction>();
}

