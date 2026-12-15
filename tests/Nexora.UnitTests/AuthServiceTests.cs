using AuthService.Models;
using AuthService.Models.Request;
using AuthService.Repository.Interface;
using AuthService.Services;
using AuthService.Services.Interface;
using CommonService.Caching;
using CommonService.Exceptions;
using CommonService.Events;
using MassTransit;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Moq;
using Xunit;

namespace Nexora.UnitTests;

public sealed class AuthServiceTests
{
    private readonly Mock<IAppUserRepository> _users = new();
    private readonly Mock<IRoleRepository> _roles = new();
    private readonly Mock<ITokenService> _tokens = new();
    private readonly Mock<IPublishEndpoint> _publisher = new();
    private readonly Mock<ICacheService> _cache = new();
    private readonly Mock<IPermissionCacheService> _permissionCache = new();
    private readonly DefaultHttpContext _httpContext = new();
    private readonly AuthServiceImpl _service;

    public AuthServiceTests()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Jwt:AccessTokenExpireSeconds"] = "900",
                ["Jwt:RefreshTokenExpireSeconds"] = "604800"
            }).Build();

        _service = new AuthServiceImpl(
            _users.Object,
            _roles.Object,
            _tokens.Object,
            configuration,
            new HttpContextAccessor { HttpContext = _httpContext },
            _publisher.Object,
            _cache.Object,
            _permissionCache.Object);
    }

    [Fact]
    public async Task RegisterAsync_DuplicateEmail_RejectsBeforeRoleLookupOrPersistence()
    {
        var request = new RegisterRequestDTO
        {
            Username = "newuser",
            Email = "taken@example.com",
            Password = "Password123!"
        };
        _users.Setup(x => x.EmailExistsAsync(request.Email)).ReturnsAsync(true);

        await Assert.ThrowsAsync<BadRequestException>(() => _service.RegisterAsync(request));

        _roles.Verify(x => x.GetByNameAsync(It.IsAny<string>()), Times.Never);
        _users.Verify(x => x.AddAsync(It.IsAny<AppUser>(), It.IsAny<CancellationToken>()), Times.Never);
        _users.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RegisterAsync_DuplicateUsername_RejectsBeforePersistence()
    {
        var request = new RegisterRequestDTO
        {
            Username = "taken",
            Email = "new@example.com",
            Password = "Password123!"
        };
        _users.Setup(x => x.EmailExistsAsync(request.Email)).ReturnsAsync(false);
        _users.Setup(x => x.UsernameExistsAsync(request.Username)).ReturnsAsync(true);

        await Assert.ThrowsAsync<BadRequestException>(() => _service.RegisterAsync(request));

        _roles.Verify(x => x.GetByNameAsync(It.IsAny<string>()), Times.Never);
        _users.Verify(x => x.AddAsync(It.IsAny<AppUser>(), It.IsAny<CancellationToken>()), Times.Never);
        _users.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RegisterAsync_MissingDefaultRole_RejectsBeforeCreatingAccount()
    {
        var request = new RegisterRequestDTO
        {
            Username = "newuser",
            Email = "new@example.com",
            Password = "Password123!"
        };
        _users.Setup(x => x.EmailExistsAsync(request.Email)).ReturnsAsync(false);
        _users.Setup(x => x.UsernameExistsAsync(request.Username)).ReturnsAsync(false);
        _roles.Setup(x => x.GetByNameAsync("USER")).ReturnsAsync((Role?)null);

        await Assert.ThrowsAsync<BadRequestException>(() => _service.RegisterAsync(request));

        _users.Verify(x => x.AddAsync(It.IsAny<AppUser>(), It.IsAny<CancellationToken>()), Times.Never);
        _cache.Verify(x => x.SetAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<TimeSpan?>(), It.IsAny<TimeSpan?>()), Times.Never);
        _users.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_UnknownEmail_RejectsCredentials()
    {
        _users.Setup(x => x.GetByEmailAsync("missing@example.com"))
            .ReturnsAsync((AppUser?)null);

        await Assert.ThrowsAsync<BadRequestException>(() => _service.LoginAsync(
            new LoginRequestDTO { Username = "missing@example.com", Password = "Password123!" }));

        _tokens.Verify(x => x.GenerateAccessToken(It.IsAny<AppUser>()), Times.Never);
        _users.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_InactiveAccount_RejectsBeforePasswordValidation()
    {
        var user = new AppUser
        {
            Email = "user@example.com",
            IsActive = false,
            IsEmailVerified = true,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Password123!"),
            Role = new Role { Name = "USER", IsActive = true }
        };
        _users.Setup(x => x.GetByEmailAsync(user.Email)).ReturnsAsync(user);

        await Assert.ThrowsAsync<BadRequestException>(() => _service.LoginAsync(
            new LoginRequestDTO { Username = user.Email, Password = "Password123!" }));

        _tokens.Verify(x => x.GenerateAccessToken(It.IsAny<AppUser>()), Times.Never);
        _users.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_UnverifiedEmail_RejectsLogin()
    {
        var user = new AppUser
        {
            Email = "user@example.com",
            IsActive = true,
            IsEmailVerified = false,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Password123!"),
            Role = new Role { Name = "USER", IsActive = true }
        };
        _users.Setup(x => x.GetByEmailAsync(user.Email)).ReturnsAsync(user);

        await Assert.ThrowsAsync<BadRequestException>(() => _service.LoginAsync(
            new LoginRequestDTO { Username = user.Email, Password = "Password123!" }));

        _tokens.Verify(x => x.GenerateAccessToken(It.IsAny<AppUser>()), Times.Never);
        _users.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_IncorrectPassword_RejectsCredentials()
    {
        var user = new AppUser
        {
            Email = "user@example.com",
            IsActive = true,
            IsEmailVerified = true,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("CorrectPassword123!"),
            Role = new Role { Name = "USER", IsActive = true }
        };
        _users.Setup(x => x.GetByEmailAsync(user.Email)).ReturnsAsync(user);

        await Assert.ThrowsAsync<BadRequestException>(() => _service.LoginAsync(
            new LoginRequestDTO { Username = user.Email, Password = "WrongPassword123!" }));

        _tokens.Verify(x => x.GenerateAccessToken(It.IsAny<AppUser>()), Times.Never);
        _users.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task VerifyEmailAsync_ValidOtp_VerifiesAccountAndConsumesOtp()
    {
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "user@example.com",
            IsEmailVerified = false
        };
        const string otp = "482915";
        _cache.Setup(x => x.GetAsync<string>("otp:register:user@example.com"))
            .ReturnsAsync(otp);
        _users.Setup(x => x.GetByEmailAsync(user.Email)).ReturnsAsync(user);
        var request = new VerifyEmailRequest { Email = user.Email, OtpCode = otp };

        await _service.VerifyEmailAsync(request);

        Assert.True(user.IsEmailVerified);
        Assert.NotNull(user.UpdatedAt);
        _users.Verify(x => x.Update(user), Times.Once);
        _users.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _cache.Verify(x => x.RemoveAsync("otp:register:user@example.com"), Times.Once);
    }

    [Fact]
    public async Task VerifyEmailAsync_IncorrectOtp_RejectsWithoutUpdatingAccount()
    {
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "user@example.com",
            IsEmailVerified = false
        };
        _cache.Setup(x => x.GetAsync<string>("otp:register:user@example.com"))
            .ReturnsAsync("111111");
        _users.Setup(x => x.GetByEmailAsync(user.Email)).ReturnsAsync(user);

        await Assert.ThrowsAsync<BadRequestException>(() => _service.VerifyEmailAsync(
            new VerifyEmailRequest { Email = user.Email, OtpCode = "222222" }));

        Assert.False(user.IsEmailVerified);
        _users.Verify(x => x.Update(It.IsAny<AppUser>()), Times.Never);
        _users.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _cache.Verify(x => x.RemoveAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task UpdateEmailAsync_SameEmailWithPasswordChange_UpdatesPasswordAndRevokesRefreshToken()
    {
        const string currentPassword = "Current-Password-123!";
        const string newPassword = "New-Password-456!";
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "admin@nexora.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(currentPassword),
            RefreshToken = "existing-refresh-token"
        };
        _users.Setup(x => x.GetByIdAsync(user.Id)).ReturnsAsync(user);
        _users.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        await _service.UpdateEmailAsync(user.Id, new UpdateEmailRequestDTO
        {
            Email = user.Email,
            CurrentPassword = currentPassword,
            NewPassword = newPassword
        });

        Assert.True(BCrypt.Net.BCrypt.Verify(newPassword, user.PasswordHash));
        Assert.False(BCrypt.Net.BCrypt.Verify(currentPassword, user.PasswordHash));
        Assert.Null(user.RefreshToken);
        _users.Verify(x => x.Update(user), Times.Once);
        _users.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _users.Verify(x => x.EmailExistsAsync(It.IsAny<string>()), Times.Never);
        _publisher.Verify(x => x.Publish(It.IsAny<UserEmailUpdatedEvent>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateEmailAsync_SameEmailWithIncorrectCurrentPassword_RejectsWithoutPersistence()
    {
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "admin@nexora.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Correct-Password-123!"),
            RefreshToken = "existing-refresh-token"
        };
        _users.Setup(x => x.GetByIdAsync(user.Id)).ReturnsAsync(user);

        await Assert.ThrowsAsync<BadRequestException>(() => _service.UpdateEmailAsync(
            user.Id,
            new UpdateEmailRequestDTO
            {
                Email = user.Email,
                CurrentPassword = "Wrong-Password-123!",
                NewPassword = "New-Password-456!"
            }));

        Assert.True(BCrypt.Net.BCrypt.Verify("Correct-Password-123!", user.PasswordHash));
        Assert.Equal("existing-refresh-token", user.RefreshToken);
        _users.Verify(x => x.Update(It.IsAny<AppUser>()), Times.Never);
        _users.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
