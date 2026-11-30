namespace ProductService.Utils.Enum;

public enum ProductStatus
{
    Active = 0,       // Selling
    Discontinued = 1, // Discontinued (locked by admin)
    OutOfStock = 2    // Out of stock (automatic when StockQuantity <= 0)
}
