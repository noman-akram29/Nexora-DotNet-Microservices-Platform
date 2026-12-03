using CommonService.Common;
using CommonService.Exceptions;
using CommonService.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using ProductService.Data;
using CommonService.Interface;
using ProductService.Models;
using ProductService.Models.Request;
using ProductService.Models.Response;
using ProductService.Repository.Interface;
using ProductService.Services.Interface;
using ProductService.Specifications;
using ProductService.Utils.Enum;

namespace ProductService.Services;

public class ProductServiceImpl : IProductService
{
    private readonly IProductRepository _productRepo;
    private readonly ICategoryRepository _categoryRepo;
    private readonly IMediaService _mediaService;
    private readonly ProductDbContext _db;
    private readonly IPublishEndpoint _publishEndpoint;

    public ProductServiceImpl(
        IProductRepository productRepo,
        ICategoryRepository categoryRepo,
        IMediaService mediaService,
        ProductDbContext db,
        IPublishEndpoint publishEndpoint)
    {
        _productRepo = productRepo;
        _categoryRepo = categoryRepo;
        _mediaService = mediaService;
        _db = db;
        _publishEndpoint = publishEndpoint;
    }

    public async Task<ResultPaginationDto<ProductResponse>> GetPagedProductsAsync(ProductFilterRequest filter)
    {
        var spec = new ProductFilterSpec(
            filter.SearchTerm,
            filter.CategoryId,
            filter.Status,
            filter.SortBy,
            filter.IsDescending,
            filter.PageNumber,
            filter.PageSize,
            filter.FromDate,
            filter.ToDate,
            filter.IncludeDeleted);

        var countSpec = new ProductFilterCountSpec(
            filter.SearchTerm,
            filter.CategoryId,
            filter.Status,
            filter.FromDate,
            filter.ToDate,
            filter.IncludeDeleted);

        var products = await _productRepo.ListAsync(spec);
        var totalCount = await _productRepo.CountAsync(countSpec);

        var items = products.Select(MapToResponse).ToList();

        return new ResultPaginationDto<ProductResponse>(items, filter.PageNumber, filter.PageSize, totalCount);
    }

    public async Task<ProductResponse> GetProductByIdAsync(Guid id)
    {
        var spec = new ProductByIdSpec(id, includeDeleted: true);
        var product = await _productRepo.GetEntityWithSpec(spec)
            ?? throw new NotFoundException($"Product not found with ID: {id}");

        return MapToResponse(product);
    }

    public async Task<ProductResponse> CreateProductAsync(CreateProductRequest request)
    {
        // Check existing category
        var categorySpec = new CategoryByIdSpec(request.CategoryId, includeDeleted: true);
        var category = await _categoryRepo.GetEntityWithSpec(categorySpec)
            ?? throw new NotFoundException($"Category not found with ID: {request.CategoryId}");

        // Handle SKU â€” automatically generate if not entered
        var sku = string.IsNullOrWhiteSpace(request.SKU)
            ? GenerateSku(request.Name)
            : request.SKU.Trim().ToUpper();

        // Check for duplicate SKU
        if (await _productRepo.SkuExistsAsync(sku))
            throw new BadRequestException($"SKU '{sku}' already exists.");

        // Determine the initial state
        var initialStatus = request.StockQuantity <= 0
            ? ProductStatus.OutOfStock
            : ProductStatus.Active;

        var product = new Product
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            SKU = sku,
            Description = request.Description,
            CategoryId = request.CategoryId,
            CostPrice = request.CostPrice,
            Price = request.Price,
            StockQuantity = request.StockQuantity,
            Unit = request.Unit,
            LowStockThreshold = request.LowStockThreshold,
            Status = initialStatus,
            ThumbnailUrl = string.IsNullOrWhiteSpace(request.ThumbnailUrl)
                ? string.Empty
                : await _mediaService.CommitFileAsync(request.ThumbnailUrl, "products"),
            ImageUrls = request.ImageUrls?.Count > 0
                ? await _mediaService.CommitMultipleAsync(request.ImageUrls, "products")
                : [],
            CreatedAt = DateTime.UtcNow
        };

        await _productRepo.AddAsync(product);
        await _productRepo.SaveChangesAsync();

        // Attach Category to map response
        product.Category = category;

        await PublishStockSnapshotAsync(product);

        return MapToResponse(product);
    }

    public async Task<ProductResponse> UpdateProductAsync(Guid id, UpdateProductRequest request)
    {
        var spec = new ProductByIdSpec(id, includeDeleted: true);
        var product = await _productRepo.GetEntityWithSpec(spec)
            ?? throw new NotFoundException($"Product not found with ID: {id}");

        // Check if the category exists
        var categorySpec = new CategoryByIdSpec(request.CategoryId, includeDeleted: true);
        var category = await _categoryRepo.GetEntityWithSpec(categorySpec)
            ?? throw new NotFoundException($"Category not found with ID: {request.CategoryId}");

        // Check if the SKU is duplicated with another product
        var newSku = request.SKU.Trim().ToUpper();
        if (!string.Equals(product.SKU, newSku, StringComparison.OrdinalIgnoreCase) &&
            await _productRepo.SkuExistsAsync(newSku, excludeId: id))
            throw new BadRequestException($"SKU '{newSku}' is already used by another product.");

        product.Name = request.Name;
        product.SKU = newSku;
        product.Description = request.Description;
        product.CategoryId = request.CategoryId;
        product.Category = category;
        product.CostPrice = request.CostPrice;
        product.Price = request.Price;
        product.Unit = request.Unit;
        product.LowStockThreshold = request.LowStockThreshold;
        // Commit image from temp/ â†’ products/ (if the URL is already products/, then CommitFileAsync returns it as is)
        product.ThumbnailUrl = string.IsNullOrWhiteSpace(request.ThumbnailUrl)
            ? string.Empty
            : await _mediaService.CommitFileAsync(request.ThumbnailUrl, "products");
        product.ImageUrls = request.ImageUrls?.Count > 0
            ? await _mediaService.CommitMultipleAsync(request.ImageUrls, "products")
            : product.ImageUrls;
        product.UpdatedAt = DateTime.UtcNow;

        // Update inventory and automatically adjust status if needed
        product.StockQuantity = request.StockQuantity;
        if (product.Status != ProductStatus.Discontinued)
        {
            product.Status = request.StockQuantity <= 0
                ? ProductStatus.OutOfStock
                : ProductStatus.Active;
        }

        _productRepo.Update(product);
        await _productRepo.SaveChangesAsync();

        await PublishStockSnapshotAsync(product);

        return MapToResponse(product);
    }

    public async Task DeleteProductAsync(Guid id)
    {
        var spec = new ProductByIdSpec(id, includeDeleted: true);
        var product = await _productRepo.GetEntityWithSpec(spec)
            ?? throw new NotFoundException($"Product not found with ID: {id}");

        // Soft delete â€” do not physically delete (according to Impl.md: keep sales history)
        product.IsDeleted = true;
        product.UpdatedAt = DateTime.UtcNow;

        _productRepo.Update(product);
        await _productRepo.SaveChangesAsync();
    }

    public async Task RestoreProductAsync(Guid id)
    {
        var spec = new ProductByIdSpec(id, includeDeleted: true);
        var product = await _productRepo.GetEntityWithSpec(spec)
            ?? throw new NotFoundException($"Product not found with ID: {id}");

        // Do not allow restore if the parent category is still locked
        if (product.Category is { IsDeleted: true })
            throw new BadRequestException(
                $"Cannot restore the product because its category \"{product.Category.Name}\" is locked. " +
                "Restore the category first.");

        product.IsDeleted = false;
        product.UpdatedAt = DateTime.UtcNow;

        _productRepo.Update(product);
        await _productRepo.SaveChangesAsync();
    }

    public async Task ToggleProductStatusAsync(Guid id, ProductStatus newStatus)
    {
        var spec = new ProductByIdSpec(id, includeDeleted: true);
        var product = await _productRepo.GetEntityWithSpec(spec)
            ?? throw new NotFoundException($"Product not found with ID: {id}");

        if (product.Status == newStatus)
            throw new BadRequestException($"The product is already in the '{newStatus}' status.");

       // Do not allow switching to Active if out of stock
        if (newStatus == ProductStatus.Active && product.StockQuantity <= 0)
            throw new BadRequestException("The product cannot be activated because its stock quantity is zero.");

        product.Status = newStatus;
        product.UpdatedAt = DateTime.UtcNow;

        _productRepo.Update(product);
        await _productRepo.SaveChangesAsync();
    }

    // ======================================================
    // HELPER: Auto-generate SKU from product name
    // Example: "Men's Shirt" â†’ "ASM-XXXXXXXX"
    // ======================================================
    private async Task PublishStockSnapshotAsync(Product product)
    {
        var cutoff = DateTime.UtcNow.AddDays(-30);

        var sales = await _db.InventoryTransactions
            .Where(x => x.ProductId == product.Id &&
                        x.Type == InventoryTransactionType.SaleOut &&
                        x.CreatedAt >= cutoff)
            .ToListAsync();

        await _publishEndpoint.Publish(new ProductStockChangedEvent
        {
            ProductId = product.Id,
            ProductName = product.Name,
            SKU = product.SKU,
            CategoryName = product.Category?.Name ?? string.Empty,
            StockQuantity = product.StockQuantity,
            LowStockThreshold = product.LowStockThreshold,
            SoldLast30Days = sales.Sum(x => x.Quantity),
            LastSoldAt = sales.Count > 0 ? sales.Max(x => x.CreatedAt) : null,
            ProcessedAt = DateTime.UtcNow
        });
    }
    private static string GenerateSku(string productName)
    {
        var words = productName
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w[0].ToString().ToUpper());

        var prefix = string.Concat(words).Length > 0
            ? string.Concat(words)
            : "PRD";

        var uniquePart = Guid.NewGuid().ToString("N")[..8].ToUpper();

        return $"{prefix}-{uniquePart}";
    }

    // ======================================================
    // HELPER: Map Product entity â†’ ProductResponse
    // ======================================================
    private static ProductResponse MapToResponse(Product p) => new()
    {
        Id = p.Id,
        Name = p.Name,
        SKU = p.SKU,
        Description = p.Description,
        CategoryId = p.CategoryId,
        CategoryName = p.Category?.Name ?? string.Empty,
        CostPrice = p.CostPrice,
        Price = p.Price,
        StockQuantity = p.StockQuantity,
        Unit = p.Unit,
        LowStockThreshold = p.LowStockThreshold,
        IsLowStock = p.StockQuantity <= p.LowStockThreshold && p.StockQuantity > 0,
        Status = p.Status.ToString(),
        ThumbnailUrl = p.ThumbnailUrl,
        ImageUrls = p.ImageUrls,
        CreatedAt = p.CreatedAt,
        UpdatedAt = p.UpdatedAt,
        IsDeleted = p.IsDeleted
    };
}
