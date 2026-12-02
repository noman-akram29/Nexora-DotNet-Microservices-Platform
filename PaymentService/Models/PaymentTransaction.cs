using PaymentService.Utils.Enum;

namespace PaymentService.Models;

/// <summary>
/// Payment transactions — 1-1 mapping with the PaymentTransactions table in the DB.
/// According to DB Analysis: 02.Database_Analysis.md Section 5.
/// </summary>
public class PaymentTransaction
{
    public Guid Id { get; set; } = Guid.NewGuid();

    // ---------- Reference to other services (no hard FK) ----------
    /// <summary>Order code from OrderService</summary>
    public Guid OrderId { get; set; }

    /// <summary>Customer code from CustomerService (nullable — COD not required)</summary>
    public Guid? CustomerId { get; set; }

    // ---------- Payment Information ----------
    /// <summary>Method: COD, BankTransfer, VNPay, Momo</summary>
    public PaymentMethod Method { get; set; }

   /// <summary>Status: Pending → Success / Failed / Refunded</summary>
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

    /// <summary>Amount to be paid</summary>
    public decimal Amount { get; set; }

    // ---------- Payment gateway information (VNPay/Momo) ----------
    /// <summary>Transaction code returned by the payment gateway (for reconciliation)</summary>
    public string? GatewayTransactionId { get; set; }

    /// <summary>Payment URL (VNPay/Momo deep link)</summary>
    public string? PaymentUrl { get; set; }

    /// <summary>Raw data from the payment gateway — saved for debugging when needed</summary>
    public string? GatewayResponse { get; set; }

    // ---------- Error / Refund ----------
    /// <summary>Reason for payment failure / refund note</summary>
    public string? FailureReason { get; set; }

    /// <summary>Amount refunded — default 0</summary>
    public decimal RefundedAmount { get; set; } = 0;

    public DateTime? RefundedAt { get; set; }

    // ---------- Timestamps ----------
    /// <summary>Time of successful payment — null if not yet paid</summary>
    public DateTime? PaidAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
