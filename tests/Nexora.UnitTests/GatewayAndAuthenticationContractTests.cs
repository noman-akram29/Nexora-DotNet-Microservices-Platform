using System.ComponentModel.DataAnnotations;
using System.Text;
using Xunit;
using ApiGateway.Config;
using AuthService.Models.Request;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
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
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var middleware = new OcelotErrorResponseMiddleware(_ =>
        {
            context.Response.StatusCode = statusCode;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(context);
        await context.Response.StartAsync();
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        var body = await reader.ReadToEndAsync();

        Assert.Equal("application/json", context.Response.ContentType);
        Assert.Contains("\"statusCode\":" + statusCode, body);
        Assert.Contains("\"error\":\"" + expectedError + "\"", body);
        Assert.Contains(expectedMessage, body);
        Assert.Contains("\"data\":null", body);
    }

    [Fact]
    public async Task GatewayErrorMiddleware_DoesNotRewriteExistingJsonErrors()
    {
        const string original = "{\"error\":\"downstream\"}";
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var middleware = new OcelotErrorResponseMiddleware(_ =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json; charset=utf-8";
            return context.Response.WriteAsync(original);
        });

        await middleware.InvokeAsync(context);
        await context.Response.StartAsync();
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);

        Assert.Equal(original, await reader.ReadToEndAsync());
    }

    [Fact]
    public async Task GatewayErrorMiddleware_DoesNotRewriteSuccessfulResponses()
    {
        const string original = "healthy";
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var middleware = new OcelotErrorResponseMiddleware(_ =>
        {
            context.Response.StatusCode = StatusCodes.Status200OK;
            return context.Response.WriteAsync(original);
        });

        await middleware.InvokeAsync(context);
        await context.Response.StartAsync();
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.Equal(original, await reader.ReadToEndAsync());
        Assert.Null(context.Response.ContentType);
    }
}
