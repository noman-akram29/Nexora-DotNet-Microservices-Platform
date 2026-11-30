using AggregatorService.Models.Request;
using AggregatorService.Services.Interfaces;
using System.Text.Json;
using System.Web;

namespace AggregatorService.Services;

public class ProductPageAggregatorService : IProductPageAggregatorService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ProductPageAggregatorService> _logger;

    public ProductPageAggregatorService(IHttpClientFactory httpClientFactory, IConfiguration configuration, ILogger<ProductPageAggregatorService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<(int StatusCode, object? Data, string? Error, string Message)> GetProductPageAsync(ProductPageRequest request)
    {
        var client = _httpClientFactory.CreateClient();
        var productBase = _configuration["Services:Product"] ?? "http://localhost:5165";
        // Product and Category are both hosted in ProductService (port 5165).
        var categoryBase = productBase;

        // Build query string cho Products
        var productQuery = HttpUtility.ParseQueryString(string.Empty);
        productQuery["pageNumber"] = request.PageNumber.ToString();
        productQuery["pageSize"] = request.PageSize.ToString();
        if (!string.IsNullOrEmpty(request.SearchTerm)) productQuery["searchTerm"] = request.SearchTerm;
        if (!string.IsNullOrEmpty(request.CategoryId)) productQuery["categoryId"] = request.CategoryId;
        if (request.Status.HasValue) productQuery["status"] = request.Status.Value.ToString();
        if (!string.IsNullOrEmpty(request.SortBy))
        {
            productQuery["sortBy"] = request.SortBy;
            productQuery["isDescending"] = request.IsDescending.ToString().ToLower();
        }
        if (!string.IsNullOrEmpty(request.FromDate)) productQuery["fromDate"] = request.FromDate;
        if (!string.IsNullOrEmpty(request.ToDate)) productQuery["toDate"] = request.ToDate;
        productQuery["includeDeleted"] = request.IncludeDeleted.ToString().ToLower();

        var productUrl = $"{productBase}/api/v1/products?{productQuery}";
        // Call the dedicated dropdown endpoint directly (unpaginated, retrieves only Id and Name).
        var categoryUrl = $"{categoryBase}/api/v1/categories/dropdown";

        _logger.LogInformation("Aggregating: Products={ProductUrl}, Categories={CategoryUrl}", productUrl, categoryUrl);

        try
        {
            // Call both APIs in parallel.
            var productTask = client.GetAsync(productUrl);
            var categoryTask = client.GetAsync(categoryUrl);

            await Task.WhenAll(productTask, categoryTask);

            var productResponse = await productTask;
            var categoryResponse = await categoryTask;

            if (!productResponse.IsSuccessStatusCode)
            {

                return ((int)productResponse.StatusCode, null, "Downstream service request failed.", "Failed to retrieve the product list.");
            }

            if (!categoryResponse.IsSuccessStatusCode)
            {

                return ((int)categoryResponse.StatusCode, null, "Downstream service request failed.", "Failed to retrieve the category list.");
            }

            var productJson = await productResponse.Content.ReadAsStringAsync();
            var categoryJson = await categoryResponse.Content.ReadAsStringAsync();

            // Parse and call .Clone() IMMEDIATELY before JsonDocument is disposed.
            // Without Clone(), JsonElement references disposed memory, causing a 500 error.
            using var productDoc = JsonDocument.Parse(productJson);
            using var categoryDoc = JsonDocument.Parse(categoryJson);

            var productData = productDoc.RootElement.TryGetProperty("data", out var pd)
                ? pd.Clone()
                : default;

            var categoryData = categoryDoc.RootElement.TryGetProperty("data", out var cd)
                ? cd.Clone()
                : default;

            // Extract the category array from the pagination wrapper (if present).
            JsonElement categoryList;
            if (categoryData.ValueKind == JsonValueKind.Object && categoryData.TryGetProperty("result", out var catResult))
                categoryList = catResult.Clone();
            else
                categoryList = categoryData;

            var result = new
            {
                products = productData,
                categories = categoryList
            };

            return (200, result, null, "Product page data retrieved successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to aggregate product page data.");
            return (500, null, "Internal Server Error", "A system error occurred while retrieving data.");
        }
    }
}
