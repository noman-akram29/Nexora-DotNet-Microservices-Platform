using ProductService.Utils.Enum;

namespace ProductService.Models;

/// <summary>
/// Product entity according to requirements Impl.md:
/// - Name, SKU, Description, Type, Purchase price, Sale price, Stock, Unit, Image, Status.
/// - Soft delete (do not permanently delete to keep sales history).
/// </summary>
public class Product
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>SKU code — can be generated automatically or entered manually</summary>
    public string SKU { get; set; } = string.Empty;

    /// <summary>Detailed product description (HTML/text from rich text editor)</summary>
    public string Description { get; set; } = string.Empty;

    // ---------- Category----------
    public Guid CategoryId { get; set; }
    public Category? Category { get; set; }

    // ---------- Price----------
    /// <summary>Import price — used to calculate profit/loss</summary>
    public decimal CostPrice { get; set; } = 0;

    /// <summary>Displayed price for customers</summary>
    public decimal Price { get; set; } = 0;

    //---------- Warehouse ----------
    /// <summary>Current stock quantity</summary>
    public int StockQuantity { get; set; } = 0;

    /// <summary>Unit of measurement: piece, kg, box, etc.</summary>
    public string Unit { get; set; } = "piece";

    /// <summary>Warning threshold for low stock (below this threshold → alert))</summary>
    public int LowStockThreshold { get; set; } = 5;

    // ---------- Trạng thái ----------
    public ProductStatus Status { get; set; } = ProductStatus.Active;

    // ---------- Photo ----------
    /// <summary>Main avatar</summary>
    public string ThumbnailUrl { get; set; } = string.Empty;

    /// <summary>List of product image URLs (store as a JSON string in the DB))</summary>
    public List<string> ImageUrls { get; set; } = new();

    // ---------- Audit ----------
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    /// <summary>Soft delete — do not physically delete to retain sales history (Impl.md)</summary>
    public bool IsDeleted { get; set; } = false;

    // ─── Navigation ───────────────────────────────────────────
    /// <summary>The entire inventory fluctuation history of this product.</summary>
    public ICollection<InventoryTransaction> InventoryTransactions { get; set; } = new List<InventoryTransaction>();
}
