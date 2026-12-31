using Microsoft.EntityFrameworkCore;
using Moq;
using ProductService.Data;
using ProductService.Models;
using ProductService.Models.Request;
using ProductService.Models.Response;
using ProductService.Repository.Interface;
using ProductService.Services;
using ProductService.Services.Interface;
using ProductService.Utils.Enum;
using Xunit;

namespace Nexora.UnitTests;

public sealed class ProductDemoDataBootstrapperTests
{
    [Fact]
    public async Task SeedIfEmptyAsync_EmptyCatalog_SeedsDemoProducts()
    {
        var options = new DbContextOptionsBuilder<ProductDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new ProductDbContext(options);
        var categoryRepository = new Mock<ICategoryRepository>();
        var categoryService = new Mock<ICategoryService>();
        var productService = new Mock<IProductService>();

        categoryRepository
            .Setup(repository => repository.NameExistsAsync(
                It.IsAny<string>(),
                It.IsAny<Guid?>()))
            .ReturnsAsync((string name, Guid? excludeId) =>
                db.Categories.Any(category =>
                    category.Name == name &&
                    (!excludeId.HasValue || category.Id != excludeId.Value)));

        categoryService
            .Setup(service => service.CreateCategoryAsync(It.IsAny<CreateCategoryRequest>()))
            .Returns((CreateCategoryRequest request) =>
            {
                var category = new Category
                {
                    Id = Guid.NewGuid(),
                    Name = request.Name,
                    Description = request.Description
                };
                db.Categories.Add(category);
                db.SaveChanges();

                return Task.FromResult(new CategoryResponse
                {
                    Id = category.Id,
                    Name = category.Name,
                    Description = category.Description
                });
            });

        productService
            .Setup(service => service.CreateProductAsync(It.IsAny<CreateProductRequest>()))
            .Returns((CreateProductRequest request) =>
            {
                var product = new Product
                {
                    Id = Guid.NewGuid(),
                    Name = request.Name,
                    SKU = request.SKU!,
                    Description = request.Description,
                    CategoryId = request.CategoryId,
                    CostPrice = request.CostPrice,
                    Price = request.Price,
                    StockQuantity = request.StockQuantity,
                    Unit = request.Unit,
                    LowStockThreshold = request.LowStockThreshold,
                    Status = request.StockQuantity == 0
                        ? ProductStatus.OutOfStock
                        : ProductStatus.Active
                };
                db.Products.Add(product);
                db.SaveChanges();

                return Task.FromResult(new ProductResponse { Id = product.Id });
            });

        await ProductDemoDataBootstrapper.SeedIfEmptyAsync(
            db,
            categoryRepository.Object,
            categoryService.Object,
            productService.Object);

        Assert.Equal(7, await db.Categories.CountAsync());
        Assert.Equal(25, await db.Products.CountAsync());
    }

    [Fact]
    public async Task SeedIfEmptyAsync_ExistingProducts_SkipsDemoCatalog()
    {
        var options = new DbContextOptionsBuilder<ProductDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new ProductDbContext(options);
        db.Products.Add(new Product
        {
            Id = Guid.NewGuid(),
            Name = "Existing catalog item",
            SKU = "REAL-001"
        });
        await db.SaveChangesAsync();

        var categoryRepository = new Mock<ICategoryRepository>();
        var categoryService = new Mock<ICategoryService>();
        var productService = new Mock<IProductService>();

        await ProductDemoDataBootstrapper.SeedIfEmptyAsync(
            db,
            categoryRepository.Object,
            categoryService.Object,
            productService.Object);

        categoryRepository.VerifyNoOtherCalls();
        categoryService.VerifyNoOtherCalls();
        productService.VerifyNoOtherCalls();
    }
}
