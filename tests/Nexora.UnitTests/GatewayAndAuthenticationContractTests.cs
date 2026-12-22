using System.ComponentModel.DataAnnotations;
using System.Text;
using Xunit;
using ApiGateway.Config;
using AuthService.Models.Request;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Nexora.UnitTests;

public class GatewayAndAuthenticationContractTests
{
    [Fact]
    public void LoginRequest_RequiresUsernameAndPassword()
    {
        var request = new LoginRequestDTO();
        var results = new List<ValidationResult>();
        var valid = Validator.TryValidateObject(
            request, new ValidationContext(request), results, validateAllProperties: true);

        Assert.False(valid);
        Assert.Contains(results, x => x.MemberNames.Contains(nameof(LoginRequestDTO.Username)));
        Assert.Contains(results, x => x.MemberNames.Contains(nameof(LoginRequestDTO.Password)));
    }

    [Fact]
    public void LoginRequest_AcceptsUsernameAndPassword()
    {
        var request = new LoginRequestDTO { Username = "qa@example.test", Password = "Test-password-123!" };
        var results = new List<ValidationResult>();

        var valid = Validator.TryValidateObject(
            request, new ValidationContext(request), results, validateAllProperties: true);

        Assert.True(valid);
        Assert.Empty(results);
    }

    [Fact]
    public void JwtConfiguration_EnforcesIssuerAudienceLifetimeSigningKeyAndZeroClockSkew()
    {
        const string issuer = "https://nexora.test";
        const string audience = "nexora-api";
        const string secret = "Nexora-Test-Only-Signing-Key-At-Least-32-Bytes";

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = issuer,
                ["Jwt:Audience"] = audience,
                ["Jwt:SecretKey"] = secret
            }).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAppJwt(configuration);
        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get("Bearer");
        var validation = options.TokenValidationParameters;

        Assert.True(validation.ValidateIssuer);
        Assert.True(validation.ValidateAudience);
        Assert.True(validation.ValidateLifetime);
        Assert.True(validation.ValidateIssuerSigningKey);
        Assert.Equal(issuer, validation.ValidIssuer);
        Assert.Equal(audience, validation.ValidAudience);
        Assert.Equal(TimeSpan.Zero, validation.ClockSkew);
        Assert.Equal(Encoding.UTF8.GetBytes(secret), Assert.IsType<SymmetricSecurityKey>(validation.IssuerSigningKey).Key);
    }

    [Theory]
    [InlineData(401, "Unauthorized", "You are not authenticated, or your token has expired.")]
    [InlineData(403, "Forbidden", "You do not have permission to access this resource.")]
    [InlineData(404, "Not Found", "The requested resource was not found on the API Gateway.")]
    [InlineData(500, "Internal Server Error", "An internal API Gateway error occurred while processing the request.")]
    public async Task GatewayErrorMiddleware_WrapsNonJsonErrorResponses(
        int statusCode, string expectedError, string expectedMessage)
    {
        var result = await SendThroughGatewayMiddlewareAsync(statusCode);

        Assert.Equal(statusCode, result.StatusCode);
        Assert.Equal("application/json", result.ContentType);
        Assert.Contains("\"statusCode\":" + statusCode, result.Body);
        Assert.Contains("\"error\":\"" + expectedError + "\"", result.Body);
        Assert.Contains(expectedMessage, result.Body);
        Assert.Contains("\"data\":null", result.Body);
    }

    [Fact]
    public async Task GatewayErrorMiddleware_DoesNotRewriteExistingJsonErrors()
    {
        const string original = "{\"error\":\"downstream\"}";
        var result = await SendThroughGatewayMiddlewareAsync(
            StatusCodes.Status401Unauthorized, "application/json; charset=utf-8", original);

        Assert.Equal(original, result.Body);
        Assert.Equal("application/json", result.ContentType);
    }

    [Fact]
    public async Task GatewayErrorMiddleware_DoesNotRewriteSuccessfulResponses()
    {
        const string original = "healthy";
        var result = await SendThroughGatewayMiddlewareAsync(StatusCodes.Status200OK, null, original);

        Assert.Equal(StatusCodes.Status200OK, result.StatusCode);
        Assert.Equal(original, result.Body);
        Assert.Null(result.ContentType);
    }

    [Fact]
    public async Task GatewayLivenessHealth_BypassesUnmatchedGatewayMiddleware()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        var app = builder.Build();
        app.MapApiGatewayHealth(new ConfigurationBuilder().Build());
        app.Run(context =>
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        });

        await app.StartAsync();

        using var client = app.GetTestClient();
        using var response = await client.GetAsync("/health/live");

        Assert.Equal(StatusCodes.Status200OK, (int)response.StatusCode);
        Assert.Contains("Healthy", await response.Content.ReadAsStringAsync());

        await app.StopAsync();
        await app.DisposeAsync();
    }

    private static async Task<(int StatusCode, string? ContentType, string Body)> SendThroughGatewayMiddlewareAsync(
        int statusCode, string? contentType = null, string? body = null)
    {
        var builder = Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();

        var app = builder.Build();
        app.UseMiddleware<OcelotErrorResponseMiddleware>();
        app.Run(async context =>
        {
            context.Response.StatusCode = statusCode;
            if (contentType is not null)
                context.Response.ContentType = contentType;

            await context.Response.StartAsync();

            if (body is not null)
                await context.Response.WriteAsync(body);
        });

        await app.StartAsync();

        using var client = app.GetTestClient();
        using var response = await client.GetAsync("/");
        var responseBody = await response.Content.ReadAsStringAsync();

        await app.StopAsync();
        await app.DisposeAsync();

        return (
            (int)response.StatusCode,
            response.Content.Headers.ContentType?.MediaType,
            responseBody);
    }
}
