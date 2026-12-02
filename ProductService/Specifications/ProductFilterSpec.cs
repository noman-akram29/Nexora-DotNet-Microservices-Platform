using System.Linq.Expressions;
using CommonService.Specifications;
using ProductService.Models;
using ProductService.Utils.Enum;

namespace ProductService.Specifications;

/// <summary>
/// Specification to filter + sort + paginate the product list.
/// Search by: Name, SKU code
/// Filter by: Product type, Status
/// </summary>
public class ProductFilterSpec : BaseSpecification<Product>
{
    public ProductFilterSpec(
        string? searchTerm,
        Guid? categoryId,
        ProductStatus? status,
        string? sortBy,
        bool isDescending,
        int pageNumber,
        int pageSize,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        bool includeDeleted = false)
        : base(p =>
            (includeDeleted || !p.IsDeleted) &&
            (string.IsNullOrEmpty(searchTerm) ||
                p.Name.ToLower().Contains(searchTerm.ToLower()) ||
                p.SKU.ToLower().Contains(searchTerm.ToLower())) &&
            (!categoryId.HasValue || p.CategoryId == categoryId.Value) &&
            (!status.HasValue || p.Status == status.Value) &&
            (!fromDate.HasValue || p.CreatedAt >= fromDate.Value) &&
            (!toDate.HasValue || p.CreatedAt <= toDate.Value.AddDays(1)))
    {
        // Include Category to get the category name
        AddInclude(p => p.Category!);

        // Dynamic sorting
        var sortMappings = new Dictionary<string, Expression<Func<Product, object>>>
        {
            ["name"] = p => p.Name,
            ["sku"] = p => p.SKU,
            ["price"] = p => p.Price,
            ["costprice"] = p => p.CostPrice,
            ["stockquantity"] = p => p.StockQuantity,
            ["status"] = p => p.Status,
            ["createdat"] = p => p.CreatedAt,
        };

        var sortKey = (sortBy ?? "createdAt").ToLower();
        var sortExpression = sortMappings.GetValueOrDefault(sortKey, sortMappings["createdat"]);

        if (isDescending)
            AddOrderByDescending(sortExpression);
        else
            AddOrderBy(sortExpression);

        ApplyPaging((pageNumber - 1) * pageSize, pageSize);
    }
}

/// <summary>
/// Only count the total number of products (no paging) — to calculate the number of pages
/// </summary>
public class ProductFilterCountSpec : BaseSpecification<Product>
{
    public ProductFilterCountSpec(
        string? searchTerm,
        Guid? categoryId,
        ProductStatus? status,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        bool includeDeleted = false)
        : base(p =>
            (includeDeleted || !p.IsDeleted) &&
            (string.IsNullOrEmpty(searchTerm) ||
                p.Name.ToLower().Contains(searchTerm.ToLower()) ||
                p.SKU.ToLower().Contains(searchTerm.ToLower())) &&
            (!categoryId.HasValue || p.CategoryId == categoryId.Value) &&
            (!status.HasValue || p.Status == status.Value) &&
            (!fromDate.HasValue || p.CreatedAt >= fromDate.Value) &&
            (!toDate.HasValue || p.CreatedAt <= toDate.Value.AddDays(1)))
    {
    }
}

/// <summary>
/// Specification to get a product by ID (including category information)
/// </summary>
public class ProductByIdSpec : BaseSpecification<Product>
{
    public ProductByIdSpec(Guid id, bool includeDeleted = false) 
        : base(p => p.Id == id && (includeDeleted || !p.IsDeleted))
    {
        AddInclude(p => p.Category!);
    }
}

/// <summary>
/// Specification to check duplicate SKU
/// </summary>
public class ProductBySkuSpec : BaseSpecification<Product>
{
    public ProductBySkuSpec(string sku) : base(p => p.SKU.ToLower() == sku.ToLower())
    {
    }
}
