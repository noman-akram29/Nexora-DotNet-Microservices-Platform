using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AuthService.Models;
using AuthService.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Nexora.UnitTests;

public sealed class TokenServiceTests
{
    private const string Secret = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string RefreshSecret = "abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789";

    private static IConfiguration BuildConfiguration(
        int accessExpiry = 900,
        int refreshExpiry = 604800,
        string? issuer = "Nexora.Auth",
        string? audience = "Nexora.Client",
        string? secret = Secret,
        string? refreshSecret = RefreshSecret)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Jwt:SecretKey"] = secret,
            ["Jwt:RefreshSecretKey"] = refreshSecret,
            ["Jwt:AccessTokenExpireSeconds"] = accessExpiry.ToString(),
            ["Jwt:RefreshTokenExpireSeconds"] = refreshExpiry.ToString(),
            ["Jwt:Issuer"] = issuer,
            ["Jwt:Audience"] = audience
        };
        return new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
    }

    private static AppUser BuildUser() => new()
    {
        Id = Guid.NewGuid(),
        Username = "nexora-user",
        Email = "user@example.com",
        Role = new Role
        {
            Id = Guid.NewGuid(),
            Name = "USER"
        }
    };

    [Fact]
    public void GenerateAccessToken_ContainsIdentityRoleAndAccessTokenClaims()
    {
        var service = new TokenService(BuildConfiguration(), new HttpContextAccessor());
        var user = BuildUser();

        var tokenText = service.GenerateAccessToken(user);
        var token = new JwtSecurityTokenHandler().ReadJwtToken(tokenText);

        Assert.Equal(user.Email, token.Claims.First(c => c.Type == ClaimTypes.Email).Value);
        Assert.Equal(user.Id.ToString(), token.Claims.First(c => c.Type == ClaimTypes.NameIdentifier).Value);
        Assert.Equal(user.Username, token.Claims.First(c => c.Type == ClaimTypes.Name).Value);
        Assert.Equal("USER", token.Claims.First(c => c.Type == ClaimTypes.Role).Value);
        Assert.Equal("access", token.Claims.First(c => c.Type == "token_type").Value);
        Assert.Equal("Nexora.Auth", token.Issuer);
        Assert.Contains("Nexora.Client", token.Audiences);
        Assert.Equal(SecurityAlgorithms.HmacSha512, token.Header.Alg);
    }

    [Fact]
    public void GenerateRefreshToken_ValidatesAndContainsRefreshTokenClaims()
    {
        var configuration = BuildConfiguration();
        var service = new TokenService(configuration, new HttpContextAccessor());
        var user = BuildUser();

        var tokenText = service.GenerateRefreshToken(user);
        var principal = service.ValidateRefreshToken(tokenText);

        Assert.NotNull(principal);
        Assert.Equal(user.Email, principal!.FindFirst(ClaimTypes.Email)?.Value);
        Assert.Equal(user.Id.ToString(), principal.FindFirst(ClaimTypes.NameIdentifier)?.Value);
        Assert.Equal("refresh", principal.FindFirst("token_type")?.Value);
    }

    [Fact]
    public void ValidateRefreshToken_RejectsAccessToken()
    {
        var service = new TokenService(BuildConfiguration(), new HttpContextAccessor());
        var accessToken = service.GenerateAccessToken(BuildUser());

        Assert.Null(service.ValidateRefreshToken(accessToken));
    }

    [Fact]
    public void ValidateRefreshToken_RejectsExpiredToken()
    {
        var configuration = BuildConfiguration(refreshExpiry: -60);
        var service = new TokenService(configuration, new HttpContextAccessor());
        var refreshToken = service.GenerateRefreshToken(BuildUser());

        Assert.Null(service.ValidateRefreshToken(refreshToken));
    }

    [Fact]
    public void ValidateRefreshToken_RejectsTokenSignedWithDifferentSecret()
    {
        var issuerConfiguration = BuildConfiguration();
        var otherConfiguration = BuildConfiguration(refreshSecret:
            "fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210");
        var issuer = new TokenService(issuerConfiguration, new HttpContextAccessor());
        var validator = new TokenService(otherConfiguration, new HttpContextAccessor());
        var refreshToken = issuer.GenerateRefreshToken(BuildUser());

        Assert.Null(validator.ValidateRefreshToken(refreshToken));
    }

    [Fact]
    public void ValidateRefreshToken_RejectsWrongIssuerOrAudience()
    {
        var issuer = new TokenService(BuildConfiguration(), new HttpContextAccessor());
        var wrongIssuer = new TokenService(
            BuildConfiguration(issuer: "Other.Issuer"), new HttpContextAccessor());
        var wrongAudience = new TokenService(
            BuildConfiguration(audience: "Other.Client"), new HttpContextAccessor());
        var token = issuer.GenerateRefreshToken(BuildUser());

        Assert.Null(wrongIssuer.ValidateRefreshToken(token));
        Assert.Null(wrongAudience.ValidateRefreshToken(token));
    }

    [Fact]
    public void GetCurrentUserEmail_ReturnsEmailFromHttpContextClaims()
    {
        var context = new DefaultHttpContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.Email, "signed-in@example.com") },
            authenticationType: "Test"));
        var service = new TokenService(BuildConfiguration(), new HttpContextAccessor
        {
            HttpContext = context
        });

        Assert.Equal("signed-in@example.com", service.GetCurrentUserEmail());
    }

    [Fact]
    public void GetCurrentUserEmail_WithoutHttpContext_ReturnsNull()
    {
        var service = new TokenService(BuildConfiguration(), new HttpContextAccessor());

        Assert.Null(service.GetCurrentUserEmail());
    }
}
