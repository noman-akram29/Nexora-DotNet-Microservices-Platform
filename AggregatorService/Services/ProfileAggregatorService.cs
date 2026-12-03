using AggregatorService.Models.Request;
using AggregatorService.Services.Interfaces;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace AggregatorService.Services;

public class ProfileAggregatorService : IProfileAggregatorService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ProfileAggregatorService> _logger;

    public ProfileAggregatorService(IHttpClientFactory httpClientFactory, IConfiguration configuration, ILogger<ProfileAggregatorService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<(bool IsSuccess, int StatusCode, object? Data, string? Error, string Message)> GetProfileAsync(
        string token, string userId)
    {
        try
        {
            var client = _httpClientFactory.CreateClient();
            client.DefaultRequestHeaders.Authorization = AuthenticationHeaderValue.Parse(token);

            var customerBase = _configuration["Services:Customer"] ?? "http://localhost:5123";
            var url = $"{customerBase}/api/v1/customers/{userId}/profile";

            var response = await client.GetAsync(url);
            var raw = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Customer profile GET failed: {Status}. {Response}",
                    (int)response.StatusCode, raw);

                return (false, (int)response.StatusCode, null, raw,
                    "Failed to retrieve customer profile.");
            }

            using var document = JsonDocument.Parse(raw);
            var root = document.RootElement;
            var data = root.TryGetProperty("data", out var property)
                ? property.Clone()
                : root.Clone();

            return (true, 200, data, null, "Profile retrieved successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve profile.");
            return (false, 500, null, ex.Message, "A system error occurred.");
        }
    }
    public async Task<(bool IsSuccess, int StatusCode, object? Data, string? Error, string Message)> UpdateProfileAsync(
        UpdateProfileAggregatedRequest request, string token, string userId)
    {
        var client = _httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = AuthenticationHeaderValue.Parse(token);

        var authBase = _configuration["Services:Auth"] ?? "http://localhost:5017";
        var customerBase = _configuration["Services:Customer"] ?? "http://localhost:5123";

        var authServiceUrl = $"{authBase}/api/v1/auth/email";
        var customerServiceUrl = $"{customerBase}/api/v1/customers/{userId}/profile";

        var jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        var authPayload = new StringContent(
            JsonSerializer.Serialize(new { email = request.Email, currentPassword = request.CurrentPassword, newPassword = request.NewPassword }, jsonOptions),
            Encoding.UTF8, "application/json");

        var customerPayload = new StringContent(
            JsonSerializer.Serialize(new { fullName = request.FullName, phone = request.Phone, address = request.Address }, jsonOptions),
            Encoding.UTF8, "application/json");

        try
        {
            var authTask = client.PutAsync(authServiceUrl, authPayload);
            var customerTask = client.PutAsync(customerServiceUrl, customerPayload);

            await Task.WhenAll(authTask, customerTask);

            var authResponse = await authTask;
            var customerResponse = await customerTask;

            if (!authResponse.IsSuccessStatusCode)
            {

                return (false, (int)authResponse.StatusCode, null, "Downstream service request failed.", "Failed to update email or password.");
            }

            if (!customerResponse.IsSuccessStatusCode)
            {

                return (false, (int)customerResponse.StatusCode, null, "Downstream service request failed.", "Failed to update customer information.");
            }

            var rawCustomerJson = await customerResponse.Content.ReadAsStringAsync();
            using var jsonDoc = JsonDocument.Parse(rawCustomerJson);
            var root = jsonDoc.RootElement;
            var customerDataJson = root.TryGetProperty("data", out var dataProp) ? dataProp.GetRawText() : "{}";
            var customerData = JsonSerializer.Deserialize<object>(customerDataJson);

            return (true, (int)customerResponse.StatusCode, customerData, null, "Profile updated successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred while updating the profile through the BFF.");
            return (false, 500, null, "Internal Server Error", "A system error occurred while updating the profile.");
        }
    }
}
