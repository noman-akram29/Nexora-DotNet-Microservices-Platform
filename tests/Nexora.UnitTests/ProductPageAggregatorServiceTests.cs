using Xunit;
using System.Collections.Concurrent;
using System.Net;
using System.Text;
using AggregatorService.Models.Request;
using AggregatorService.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Nexora.UnitTests;

public class ProductPageAggregatorServiceTests
{
    [Fact]
    public async Task GetProductPageAsync_ReturnsProductsAndUnwrappedCategoryResult()
    {
        var handler = new StubHttpMessageHandler(request =>
            request.RequestUri!.AbsolutePath.EndsWith("/categories/dropdown", StringComparison.Ordinal)
                ? JsonResponse(HttpStatusCode.OK, """{"data":{"result":[{"id":"cat-1","name":"Shirts"}]}}""")
                : JsonResponse(HttpStatusCode.OK, """{"data":{"result":[{"id":"prod-1","name":"Oxford"}]}}"""));
        var service = CreateService(handler, "https://products.test");

        var result = await service.GetProductPageAsync(new ProductPageRequest());

        Assert.Equal(200, result.StatusCode);
        Assert.Null(result.Error);
        Assert.NotNull(result.Data);
        var dataType = result.Data!.GetType();
        var products = (System.Text.Json.JsonElement)dataType.GetProperty("products")!.GetValue(result.Data)!;
        var categories = (System.Text.Json.JsonElement)dataType.GetProperty("categories")!.GetValue(result.Data)!;
        Assert.Equal("prod-1", products.GetProperty("result")[0].GetProperty("id").GetString());
        Assert.Equal("cat-1", categories[0].GetProperty("id").GetString());
    }

    [Fact]
    public async Task GetProductPageAsync_ForwardsAllSupportedQueryFilters()
    {
        var handler = new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, """{"data":{"result":[]}}"""));
        var service = CreateService(handler, "https://products.test");
        var request = new ProductPageRequest
        {
            PageNumber = 3,
            PageSize = 25,
            SearchTerm = "blue shirt",
            CategoryId = "category-7",
            Status = 2,
            SortBy = "price",
            IsDescending = true,
            FromDate = "2026-01-01",
            ToDate = "2026-12-01",
            IncludeDeleted = true
        };

        var result = await service.GetProductPageAsync(request);

        Assert.Equal(200, result.StatusCode);
        var productRequest = Assert.Single(handler.Requests.Where(r => r.AbsolutePath.EndsWith("/api/v1/products", StringComparison.Ordinal)));
        var query = System.Web.HttpUtility.ParseQueryString(productRequest.Query);
        Assert.Equal("3", query["pageNumber"]);
        Assert.Equal("25", query["pageSize"]);
        Assert.Equal("blue shirt", query["searchTerm"]);
        Assert.Equal("category-7", query["categoryId"]);
        Assert.Equal("2", query["status"]);
        Assert.Equal("price", query["sortBy"]);
        Assert.Equal("true", query["isDescending"]);
        Assert.Equal("2026-01-01", query["fromDate"]);
        Assert.Equal("2026-12-01", query["toDate"]);
        Assert.Equal("true", query["includeDeleted"]);
    }

    [Fact]
    public async Task GetProductPageAsync_WhenProductServiceFails_ReturnsItsStatus()
    {
        var handler = new StubHttpMessageHandler(request =>
            request.RequestUri!.AbsolutePath.EndsWith("/categories/dropdown", StringComparison.Ordinal)
                ? JsonResponse(HttpStatusCode.OK, """{"data":[]}""")
                : JsonResponse(HttpStatusCode.ServiceUnavailable, "{}"));
        var service = CreateService(handler, "https://products.test");

        var result = await service.GetProductPageAsync(new ProductPageRequest());

        Assert.Equal(503, result.StatusCode);
        Assert.Null(result.Data);
        Assert.Equal("Downstream service request failed.", result.Error);
        Assert.Equal("Failed to retrieve the product list.", result.Message);
    }

    [Fact]
    public async Task GetProductPageAsync_WhenCategoryServiceFails_ReturnsItsStatus()
    {
        var handler = new StubHttpMessageHandler(request =>
            request.RequestUri!.AbsolutePath.EndsWith("/categories/dropdown", StringComparison.Ordinal)
                ? JsonResponse(HttpStatusCode.BadGateway, "{}")
                : JsonResponse(HttpStatusCode.OK, """{"data":{"result":[]}}"""));
        var service = CreateService(handler, "https://products.test");

        var result = await service.GetProductPageAsync(new ProductPageRequest());

        Assert.Equal(502, result.StatusCode);
        Assert.Null(result.Data);
        Assert.Equal("Downstream service request failed.", result.Error);
        Assert.Equal("Failed to retrieve the category list.", result.Message);
    }

    [Fact]
    public async Task GetProductPageAsync_WhenDownstreamJsonIsMalformed_ReturnsInternalServerError()
    {
        var handler = new StubHttpMessageHandler(_ => JsonResponse(HttpStatusCode.OK, "not-json"));
        var service = CreateService(handler, "https://products.test");

        var result = await service.GetProductPageAsync(new ProductPageRequest());

        Assert.Equal(500, result.StatusCode);
        Assert.Null(result.Data);
        Assert.Equal("Internal Server Error", result.Error);
    }

    private static ProductPageAggregatorService CreateService(StubHttpMessageHandler handler, string productBase)
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(handler, disposeHandler: false));
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Services:Product"] = productBase })
            .Build();
        return new ProductPageAggregatorService(factory.Object, configuration, NullLogger<ProductPageAggregatorService>.Instance);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string json) =>
        new(statusCode) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public ConcurrentBag<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            return Task.FromResult(responder(request));
        }
    }
}
