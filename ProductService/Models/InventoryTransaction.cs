using ProductService.Utils.Enum;

namespace ProductService.Models;

/// <summary>
/// Inventory card — records every change in the quantity of each product.
/// Helps accurately reconcile inventory and trace the cause of stock fluctuations.
/// </summary>
public class InventoryTransaction
{
    public Guid Id { get; set; }

    // ─── Link ─────────────────────────────────────────────
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }

   // ─── Business ────────────────────────────────────────────
/// <summary>Type of warehouse movement.</summary>
    public InventoryTransactionType Type { get; set; }

    /// <summary>
   /// Quantity change (always POSITIVE).
/// The system will automatically ± to Product.StockQuantity depending on Type.
    /// </summary>
    public int Quantity { get; set; }

    /// <summary>
    /// Inventory quantity AFTER executing this transaction (snapshot for reconciliation).
    /// </summary>
    public int StockAfter { get; set; }

    /// <summary>
    /// Order ID causing this transaction (if any).
/// Example: SaleOut → OrderId; ReturnIn → Cancelled OrderId.
    /// </summary>
    public Guid? ReferenceOrderId { get; set; }

    /// <summary>Note the reason for the adjustment (applies when Type = Adjustment).</summary>
    public string Note { get; set; } = string.Empty;

    // ─── Audit ────────────────────────────────────────────────
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>ID of the Admin performing the transaction (for Adjustment & StockIn).</summary>
    public Guid? CreatedByUserId { get; set; }
}
