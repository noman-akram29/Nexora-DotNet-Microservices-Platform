using CommonService.Exceptions;
using CommonService.Interfaces;
using CommonService.Specifications;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Moq;
using ProductService.Data;
using ProductService.Models;
using ProductService.Repository.Interface;
using ProductService.Services;
using ProductService.Utils.Enum;
using Xunit;

namespace Nexora.UnitTests;

public sealed class ProductServiceTests : IDisposable
{
    private readonly Mock<IProductRepository> _products = new();
    private readonly Mock<ICategoryRepository> _categories = new();
    private readonly Mock<IMediaService> _media = new();
    private readonly Mock<IPublishEndpoint> _publisher = new();
    private readonly ProductDbContext _db;
    private readonly ProductServiceImpl _service;

    public ProductServiceTests()
    {
        var options = new DbContextOptionsBuilder<ProductDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new ProductDbContext(options);
        _service = new ProductServiceImpl(
            _products.Object, _categories.Object, _media.Object, _db, _publisher.Object);

        _products.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
    }

    private void GivenProduct(Product product)
    {
        _products.Setup(x => x.GetEntityWithSpec(
                It.IsAny<ISpecification<Product>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(product);
    }

    [Fact]
    public async Task ToggleProductStatusAsync_ActivatingOutOfStockProduct_RejectsChange()
    {
        var product = new Product
        {
            Id = Guid.NewGuid(),
            StockQuantity = 0,
            Status = ProductStatus.OutOfStock
        };
        GivenProduct(product);

        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.ToggleProductStatusAsync(product.Id, ProductStatus.Active));

        Assert.Equal(ProductStatus.OutOfStock, product.Status);
        _products.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ToggleProductStatusAsync_SameStatus_RejectsNoOp()
    {
        var product = new Product
        {
            Id = Guid.NewGuid(),
            StockQuantity = 5,
            Status = ProductStatus.Active
        };
        GivenProduct(product);

        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.ToggleProductStatusAsync(product.Id, ProductStatus.Active));

        _products.Verify(x => x.Update(It.IsAny<Product>()), Times.Never);
        _products.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ToggleProductStatusAsync_ValidStatusChange_PersistsNewStatus()
    {
        var product = new Product
        {
            Id = Guid.NewGuid(),
            StockQuantity = 8,
            Status = ProductStatus.Active
        };
        GivenProduct(product);

        await _service.ToggleProductStatusAsync(product.Id, ProductStatus.Discontinued);

        Assert.Equal(ProductStatus.Discontinued, product.Status);
        Assert.NotNull(product.UpdatedAt);
        _products.Verify(x => x.Update(product), Times.Once);
        _products.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteProductAsync_SoftDeletesProductWithoutPhysicalDelete()
    {
        var product = new Product { Id = Guid.NewGuid(), IsDeleted = false };
        GivenProduct(product);

        await _service.DeleteProductAsync(product.Id);

        Assert.True(product.IsDeleted);
        Assert.NotNull(product.UpdatedAt);
        _products.Verify(x => x.Update(product), Times.Once);
        _products.Verify(x => x.Delete(It.IsAny<Product>()), Times.Never);
        _products.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RestoreProductAsync_RejectsWhenCategoryIsDeleted()
    {
        var product = new Product
        {
            Id = Guid.NewGuid(),
            IsDeleted = true,
            Category = new Category { Id = Guid.NewGuid(), Name = "Archived", IsDeleted = true }
        };
        GivenProduct(product);

        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.RestoreProductAsync(product.Id));

        Assert.True(product.IsDeleted);
        _products.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RestoreProductAsync_WhenCategoryIsActive_RestoresProduct()
    {
        var product = new Product
        {
            Id = Guid.NewGuid(),
            IsDeleted = true,
            Category = new Category { Id = Guid.NewGuid(), Name = "Active", IsDeleted = false }
        };
        GivenProduct(product);

        await _service.RestoreProductAsync(product.Id);

        Assert.False(product.IsDeleted);
        _products.Verify(x => x.Update(product), Times.Once);
        _products.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    public void Dispose() => _db.Dispose();
}
