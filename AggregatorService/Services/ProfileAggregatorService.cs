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

            var authBody = await authResponse.Content.ReadAsStringAsync();
            var customerBody = await customerResponse.Content.ReadAsStringAsync();

            if (!authResponse.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Profile update rejected by AuthService. UserId={UserId}, Status={Status}, Response={Response}",
                    userId, (int)authResponse.StatusCode, authBody);

                return (false, (int)authResponse.StatusCode, null, authBody,
                    ExtractDownstreamMessage(authBody) ?? "Failed to update email or password.");
            }

            if (!customerResponse.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Profile update rejected by CustomerService. UserId={UserId}, Status={Status}, Response={Response}",
                    userId, (int)customerResponse.StatusCode, customerBody);

                return (false, (int)customerResponse.StatusCode, null, customerBody,
                    ExtractDownstreamMessage(customerBody) ?? "Failed to update customer information.");
            }

            using var jsonDoc = JsonDocument.Parse(customerBody);
            var root = jsonDoc.RootElement;
            var customerDataJson = root.TryGetProperty("data", out var dataProp) ? dataProp.GetRawText() : "{}";
            var customerData = JsonSerializer.Deserialize<object>(customerDataJson);

            return (true, (int)customerResponse.StatusCode, customerData, null, "Profile updated successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred while updating the profile through the BFF. UserId={UserId}", userId);
            return (false, 500, null, "Internal Server Error", "A system error occurred while updating the profile.");
        }
    }

    private static string? ExtractDownstreamMessage(string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
            return null;

        try
        {
            using var document = JsonDocument.Parse(responseBody);
            var root = document.RootElement;

            if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
            {
                var validationMessages = errors.EnumerateObject()
                    .SelectMany(property => property.Value.ValueKind == JsonValueKind.Array
                        ? property.Value.EnumerateArray().Select(value => value.ToString())
                        : new[] { property.Value.ToString() })
                    .Where(message => !string.IsNullOrWhiteSpace(message))
                    .ToArray();

                if (validationMessages.Length > 0)
                    return string.Join(" ", validationMessages);
            }

            if (root.TryGetProperty("message", out var messageElement) &&
                messageElement.ValueKind == JsonValueKind.String)
            {
                var message = messageElement.GetString();
                if (!string.IsNullOrWhiteSpace(message) &&
                    !string.Equals(message, "An error occurred.", StringComparison.OrdinalIgnoreCase))
                    return message;
            }

            if (root.TryGetProperty("title", out var titleElement) &&
                titleElement.ValueKind == JsonValueKind.String)
                return titleElement.GetString();
        }
        catch (JsonException)
        {
            // The downstream service returned plain text rather than JSON.
        }

        return responseBody.Length <= 500 ? responseBody : responseBody[..500];
    }
}
