namespace ProductService.Utils.Enum;

public enum InventoryTransactionType
{
    /// <summary>Import goods into the warehouse (purchase from supplier)</summary>
    StockIn = 0,

    /// <summary>
    /// Stock deducted when an order is created (OrderCreated) or, for legacy flows,
    /// when status moves to Processing/Completed. Idempotent per OrderId.
    /// </summary>
    SaleOut = 1,

    /// <summary>Return goods to the warehouse due to order cancellation (OrderCancelled)</summary>
    ReturnIn = 2,

    /// <summary>Manual adjustment (inventory, loss...)</summary>
    Adjustment = 3,
}
