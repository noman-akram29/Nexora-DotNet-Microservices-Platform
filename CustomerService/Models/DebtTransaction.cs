using CustomerService.Utils.Enum;

namespace CustomerService.Models;

/// <summary>
/// Record each customer's debt transaction.
/// This history allows accurate reconciliation whenever the debt balance changes.
/// </summary>
public class DebtTransaction
{
    public Guid Id { get; set; }

   // ─── Link ─────────────────────────────────────────────
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }

    /// <summary>
    /// If the debt transaction arises from a specific order (e.g., COD not yet collected),
/// record the OrderId to trace the origin of the debt.
/// </summary>
    public Guid? ReferenceOrderId { get; set; }

    // ─── Operations ────────────────────────────────────────────
    /// <summary>Transaction type: New debt (NewDebt) or Payment.</summary>
    public DebtTransactionType Type { get; set; }

    /// <summary>
    /// The transaction amount (always a POSITIVE number).
/// The system will automatically ± to the Customer's DebtAmount depending on the Type.
    /// </summary>
    public decimal Amount { get; set; }

    /// <summary>Note entered by Admin when creating a receipt (e.g., "Customer pays 500k in cash").</summary>
    public string Note { get; set; } = string.Empty;

    // ─── Audit ────────────────────────────────────────────────
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>The Admin account ID that performed this transaction (for accountability).</summary>
    public Guid? CreatedBy { get; set; }
}
