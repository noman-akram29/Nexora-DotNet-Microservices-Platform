using CommonService.Common;
using CommonService.Specifications;
using Xunit;

namespace Nexora.UnitTests;

public sealed class SpecificationEvaluatorTests
{
    private sealed class Product
    {
        public int Id { get; init; }
        public decimal Price { get; init; }
        public bool Active { get; init; }
    }

    private sealed class ActiveProducts : BaseSpecification<Product>
    {
        public ActiveProducts(int skip, int take) : base(p => p.Active)
        {
            AddOrderBy(p => p.Price);
            ApplyPaging(skip, take);
        }
    }

    private sealed class DescendingProducts : BaseSpecification<Product>
    {
        public DescendingProducts() => AddOrderByDescending(p => p.Price);
    }

    [Fact]
    public void GetQuery_AppliesCriteriaOrderingAndPaging()
    {
        var products = new[]
        {
            new Product { Id = 1, Price = 30m, Active = true },
            new Product { Id = 2, Price = 10m, Active = true },
            new Product { Id = 3, Price = 20m, Active = false },
            new Product { Id = 4, Price = 20m, Active = true }
        }.AsQueryable();

        var result = SpecificationEvaluator<Product>.GetQuery(
            products, new ActiveProducts(1, 1)).ToList();

        Assert.Single(result);
        Assert.Equal(4, result[0].Id);
    }

    [Fact]
    public void GetQuery_AppliesDescendingOrdering()
    {
        var products = new[]
        {
            new Product { Id = 1, Price = 10m },
            new Product { Id = 2, Price = 30m },
            new Product { Id = 3, Price = 20m }
        }.AsQueryable();

        var result = SpecificationEvaluator<Product>.GetQuery(
            products, new DescendingProducts()).Select(p => p.Id).ToArray();

        Assert.Equal(new[] { 2, 3, 1 }, result);
    }

    [Fact]
    public void PaginationDto_ProducesCorrectMetadata()
    {
        var dto = new ResultPaginationDto<int>(new[] { 11, 12, 13 }, 2, 3, 8);

        Assert.Equal(new[] { 11, 12, 13 }, dto.Result);
        Assert.Equal(2, dto.Meta!.Page);
        Assert.Equal(3, dto.Meta.PageSize);
        Assert.Equal(8, dto.Meta.Total);
        Assert.Equal(3, dto.Meta.Pages);
    }

    [Fact]
    public void PaginationDto_EmptyCollectionHasZeroPages()
    {
        var dto = new ResultPaginationDto<int>(Array.Empty<int>(), 1, 10, 0);

        Assert.Empty(dto.Result!);
        Assert.Equal(0, dto.Meta!.Pages);
        Assert.Equal(0, dto.Meta.Total);
    }
}
