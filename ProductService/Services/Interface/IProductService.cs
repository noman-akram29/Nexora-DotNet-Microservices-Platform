using CommonService.Common;
using ProductService.Models.Request;
using ProductService.Models.Response;
using ProductService.Utils.Enum;

namespace ProductService.Services.Interface;

public interface IProductService
{
    /// <summary>Get the product list with filter + pagination</summary>
    Task<ResultPaginationDto<ProductResponse>> GetPagedProductsAsync(ProductFilterRequest filter);

    /// <summary>Get the details of a product by ID</summary>
    Task<ProductResponse> GetProductByIdAsync(Guid id);

    /// <summary>Create new product (SKU auto-generated if not entered)</summary>
    Task<ProductResponse> CreateProductAsync(CreateProductRequest request);

    /// <summary>Update product information</summary>
    Task<ProductResponse> UpdateProductAsync(Guid id, UpdateProductRequest request);

    /// <summary>Soft delete product (according to Impl.md: retain sales history)</summary>
    Task DeleteProductAsync(Guid id);

    /// <summary>Restore a product that has been soft deleted</summary>
    Task RestoreProductAsync(Guid id);

    /// <summary>Lock / Unlock product (change status to Discontinued / Available for sale)</summary>
    Task ToggleProductStatusAsync(Guid id, ProductStatus newStatus);
}
