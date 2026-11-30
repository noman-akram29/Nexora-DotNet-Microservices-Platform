using CommonService.Repository;
using ProductService.Models;

namespace ProductService.Repository.Interface;

/// <summary>
/// Inherit IGenericRepository to have CRUD + Specification.
/// Add additional methods specific to Product.
/// </summary>
public interface IProductRepository : IGenericRepository<Product>
{
    /// <summary>Check if the SKU already exists (including those that have been soft deleted)</summary>
    Task<bool> SkuExistsAsync(string sku, Guid? excludeId = null);

    /// <summary>Subtract inventory when the order is confirmed</summary>
    Task DecreaseStockAsync(Guid productId, int quantity);

    /// <summary>Return inventory when the order is canceled</summary>
    Task IncreaseStockAsync(Guid productId, int quantity);
}
