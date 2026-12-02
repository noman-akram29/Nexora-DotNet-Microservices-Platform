namespace ProductService.Utils.Enum;

public enum InventoryTransactionType
{
    /// <summary>Import goods into the warehouse (purchase from supplier)</summary>
    StockIn = 0,

    /// <summary>Ship goods from the warehouse because the order has been approved (OrderCompleted)</summary>
    SaleOut = 1,

    /// <summary>Return goods to the warehouse due to order cancellation (OrderCancelled)</summary>
    ReturnIn = 2,

   /// <summary>Manual adjustment (inventory, loss...)</summary>
    Adjustment = 3,
}
