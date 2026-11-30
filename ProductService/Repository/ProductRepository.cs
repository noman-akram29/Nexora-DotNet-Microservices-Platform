using CommonService.Repository;
using Microsoft.EntityFrameworkCore;
using ProductService.Data;
using ProductService.Models;
using ProductService.Repository.Interface;
using ProductService.Utils.Enum;

namespace ProductService.Repository;

public class ProductRepository : GenericRepository<ProductDbContext, Product>, IProductRepository
{
    public ProductRepository(ProductDbContext context) : base(context)
    {
    }

    public async Task<bool> SkuExistsAsync(string sku, Guid? excludeId = null)
    {
       // IgnoreQueryFilters() to check both records including those soft deleted
        var query = _context.Products.IgnoreQueryFilters()
            .Where(p => p.SKU.ToLower() == sku.ToLower());

        if (excludeId.HasValue)
            query = query.Where(p => p.Id != excludeId.Value);

        return await query.AnyAsync();
    }

    public async Task DecreaseStockAsync(Guid productId, int quantity)
    {
        var product = await _context.Products.FindAsync(productId)
            ?? throw new InvalidOperationException($"Product not found with ID: {productId}");

        if (product.StockQuantity < quantity)
            throw new InvalidOperationException($"Insufficient stock for product '{product.Name}'. Available: {product.StockQuantity}, required: {quantity}.");

        product.StockQuantity -= quantity;
        product.UpdatedAt = DateTime.UtcNow;

       // Automatically update status when out of stock
        if (product.StockQuantity <= 0)
            product.Status = ProductStatus.OutOfStock;

        await _context.SaveChangesAsync();
    }

    public async Task IncreaseStockAsync(Guid productId, int quantity)
    {
        var product = await _context.Products.FindAsync(productId)
            ?? throw new InvalidOperationException($"Product not found with ID: {productId}");

        product.StockQuantity += quantity;
        product.UpdatedAt = DateTime.UtcNow;

       // If previously OutOfStock → switch back to Active when there is stock
        if (product.Status == ProductStatus.OutOfStock && product.StockQuantity > 0)
            product.Status = ProductStatus.Active;

        await _context.SaveChangesAsync();
    }
}
