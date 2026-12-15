using System.Security.Cryptography;
using AuthService.Models;
using AuthService.Models.Request;
using AuthService.Models.Response;
using AuthService.Repository.Interface;
using AuthService.Services.Interface;
using CommonService.Caching;
using CommonService.Events;
using CommonService.Exceptions;
using CommonService.Models;
using MassTransit;

namespace AuthService.Services;

public class AuthServiceImpl : IAuthService
{
    private readonly IAppUserRepository _userRepo;
    private readonly IRoleRepository _roleRepo;
    private readonly ITokenService _tokenService;
    private readonly IConfiguration _configuration;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ICacheService _cache;
    private readonly IPermissionCacheService _permissionCache;

    public AuthServiceImpl(
        IAppUserRepository userRepo,
        IRoleRepository roleRepo,
        ITokenService tokenService,
        IConfiguration configuration,
        IHttpContextAccessor httpContextAccessor,
        IPublishEndpoint publishEndpoint,
        ICacheService cache,
        IPermissionCacheService permissionCache)
    {
        _userRepo = userRepo;
        _roleRepo = roleRepo;
        _tokenService = tokenService;
        _configuration = configuration;
        _httpContextAccessor = httpContextAccessor;
        _publishEndpoint = publishEndpoint;
        _cache = cache;
        _permissionCache = permissionCache;
    }

    // Login
    public async Task<LoginResponseDTO> LoginAsync(LoginRequestDTO request)
    {
        var user = await _userRepo.GetByEmailAsync(request.Username)
            ?? throw new BadRequestException("Invalid email or password.");

        if (!user.IsActive)
            throw new BadRequestException("Your account has been locked.");

        if (user.Role == null || !user.Role.IsActive)
            throw new BadRequestException("Your assigned role is inactive or unavailable.");

        if (!user.IsEmailVerified)
            throw new BadRequestException($"Your email address has not been verified. Please check your inbox and verify your email.|{user.Email}");

        if (!BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            throw new BadRequestException("Invalid email or password.");

        var accessToken = _tokenService.GenerateAccessToken(user);
        var refreshToken = _tokenService.GenerateRefreshToken(user);

        user.RefreshToken = refreshToken;
        user.UpdatedAt = DateTime.UtcNow;
        _userRepo.Update(user);
        await _userRepo.SaveChangesAsync();

        SetRefreshTokenCookie(refreshToken);
        await PushPermissionsToCacheAsync(user); // Update Redis

        return BuildLoginResponse(accessToken, user);
    }

    // Register
    public async Task<RegisterResponseDTO> RegisterAsync(RegisterRequestDTO request)
    {
        if (await _userRepo.EmailExistsAsync(request.Email))
            throw new BadRequestException($"Email '{request.Email}' is already registered.");

        if (await _userRepo.UsernameExistsAsync(request.Username))
            throw new BadRequestException($"Username '{request.Username}' is already taken.");

        // Assign the default "USER" Role to the new account
        var defaultRole = await _roleRepo.GetByNameAsync("USER")
            ?? throw new BadRequestException("The 'USER' role does not exist. Please seed the required data first.");

        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            Username = request.Username,
            Email = request.Email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            IsActive = true,
            IsEmailVerified = false, // Await OTP verification
            RoleId = defaultRole.Id,
            CreatedAt = DateTime.UtcNow,
        };

        await _userRepo.AddAsync(user);

        // Generate OTP and store it in Redis with a TTL of 5 minutes
        var otp = GenerateOtp();
        await _cache.SetAsync($"otp:register:{request.Email.ToLowerInvariant()}", otp, TimeSpan.FromMinutes(5));

        // Publish UserRegistered event (CustomerService creates the profile)
        await _publishEndpoint.Publish(new UserRegisteredEvent
        {
            UserId = user.Id,
            Username = user.Username,
            Email = user.Email,
            RegisteredAt = user.CreatedAt
        });

        // Publish an event to send the OTP email via NotificationService
        await _publishEndpoint.Publish(new OtpRequestedEvent
        {
            Email = user.Email,
            OtpCode = otp,
            OtpType = "REGISTER"
        });

        // A single SaveChanges call: save AppUser + OutboxMessages together
        await _userRepo.SaveChangesAsync();

        return new RegisterResponseDTO
        {
            Id = user.Id,
            Username = user.Username,
            Email = user.Email,
            CreatedAt = user.CreatedAt,
        };
    }

    // Get Account

    public async Task<LoginResponseDTO> GetAccountAsync(string email)
    {
        var user = await _userRepo.GetByEmailAsync(email)
            ?? throw new NotFoundException($"User not found: {email}");

        return BuildLoginResponse(null, user);
    }

    // Refresh Token
    public async Task<LoginResponseDTO> RefreshTokenAsync(string refreshToken)
    {
        var principal = _tokenService.ValidateRefreshToken(refreshToken)
            ?? throw new BadRequestException("The refresh token is invalid or has expired.");

        var email = principal.Claims
            .FirstOrDefault(c => c.Type == System.Security.Claims.ClaimTypes.Email)?.Value
            ?? throw new BadRequestException("The refresh token does not contain an email address.");

        var user = await _userRepo.GetByRefreshTokenAsync(refreshToken)
            ?? throw new BadRequestException("The refresh token does not match. Please sign in again.");

        if (user.Email != email)
            throw new BadRequestException("The refresh token is invalid.");

        if (!user.IsActive)
            throw new BadRequestException("Your account has been locked.");

        if (!user.IsEmailVerified)
            throw new BadRequestException("Your email address has not been verified.");

        if (user.Role == null || !user.Role.IsActive)
            throw new BadRequestException("Your assigned role is inactive or unavailable.");

        var newAccessToken = _tokenService.GenerateAccessToken(user);
        var newRefreshToken = _tokenService.GenerateRefreshToken(user);

        user.RefreshToken = newRefreshToken;
        user.UpdatedAt = DateTime.UtcNow;
        _userRepo.Update(user);
        await _userRepo.SaveChangesAsync();

        SetRefreshTokenCookie(newRefreshToken);
        await PushPermissionsToCacheAsync(user); // Update Redis

        return BuildLoginResponse(newAccessToken, user);
    }

    // Logout
    public async Task LogoutAsync(string email)
    {
        var user = await _userRepo.GetByEmailAsync(email);
        if (user == null) return;

        user.RefreshToken = null;
        user.UpdatedAt = DateTime.UtcNow;
        _userRepo.Update(user);
        await _userRepo.SaveChangesAsync();

        // Clear cookies
        _httpContextAccessor.HttpContext?.Response.Cookies.Delete("refresh_token");

        // Clear the Redis permission cache
        await _permissionCache.RemoveAsync(email);
    }

    // Update Email
    public async Task UpdateEmailAsync(Guid userId, UpdateEmailRequestDTO request)
    {
        var user = await _userRepo.GetByIdAsync(userId)
            ?? throw new NotFoundException("The account does not exist.");

        // Password fields must be supplied together.
        bool hasCurrentPassword = !string.IsNullOrWhiteSpace(request.CurrentPassword);
        bool hasNewPassword = !string.IsNullOrWhiteSpace(request.NewPassword);

        if (hasCurrentPassword != hasNewPassword)
            throw new BadRequestException("Current password and new password must be provided together.");

        var emailChanged = !user.Email.Equals(request.Email, StringComparison.OrdinalIgnoreCase);
        var passwordChanged = hasCurrentPassword && hasNewPassword;

        // Validate the current password even when the email address is unchanged.
        if (passwordChanged &&
            !BCrypt.Net.BCrypt.Verify(request.CurrentPassword!, user.PasswordHash))
            throw new BadRequestException("The current password is incorrect.");

        // Check uniqueness only when the email is actually changing.
        if (emailChanged && await _userRepo.EmailExistsAsync(request.Email))
            throw new BadRequestException($"Email '{request.Email}' is already in use by another user.");

        // A request with no effective changes is a safe no-op.
        if (!emailChanged && !passwordChanged)
            return;

        var previousEmail = user.Email;
        if (emailChanged)
            user.Email = request.Email;

        if (passwordChanged)
        {
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword!);
            user.RefreshToken = null;
        }

        user.UpdatedAt = DateTime.UtcNow;
        _userRepo.Update(user);

        // Publish only when the email changes; SaveChanges flushes the outbox.
        if (emailChanged)
        {
            await _publishEndpoint.Publish(new UserEmailUpdatedEvent
            {
                UserId = user.Id,
                NewEmail = user.Email,
                UpdatedAt = user.UpdatedAt.Value
            });
        }

        await _userRepo.SaveChangesAsync();

        if (passwordChanged)
            _httpContextAccessor.HttpContext?.Response.Cookies.Delete("refresh_token");

        if (emailChanged)
        {
            await _permissionCache.RemoveAsync(previousEmail);
            await _permissionCache.RemoveAsync(user.Email);
        }
    }

    // Change Password (user changes themselves)
    public async Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request)
    {
        var user = await _userRepo.GetByIdAsync(userId)
            ?? throw new NotFoundException("The account does not exist.");

        if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash))
            throw new BadRequestException("The current password is incorrect.");

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        user.RefreshToken = null;
        user.UpdatedAt = DateTime.UtcNow;

        _userRepo.Update(user);
        await _userRepo.SaveChangesAsync();

        _httpContextAccessor.HttpContext?.Response.Cookies.Delete("refresh_token");
    }

    // Private
    private void SetRefreshTokenCookie(string refreshToken)
    {
        var expireSeconds = int.Parse(_configuration["Jwt:RefreshTokenExpireSeconds"] ?? "604800");
        _httpContextAccessor.HttpContext!.Response.Cookies.Append("refresh_token", refreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = _httpContextAccessor.HttpContext!.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            MaxAge = TimeSpan.FromSeconds(expireSeconds)
        });
    }

    /// <summary>
    /// Push the User's list of Permissions into Redis Cache.
    /// Key: "perm:{email}", TTL = AccessToken expiration time.
    /// Called after Login and RefreshToken to ensure the cache is always up to date.
    /// </summary>
    private async Task PushPermissionsToCacheAsync(AppUser user)
    {
        var permissions = user.Role?.Permissions?.Select(p => new PermissionCacheDto
        {
            ApiPath = p.ApiPath,
            Method = p.Method,
            Module = p.Module
        }).ToList() ?? new List<PermissionCacheDto>();

        var expireSeconds = int.Parse(
            _configuration["Jwt:AccessTokenExpireSeconds"] ?? "900"); // 15 minutes default

        await _permissionCache.SetAsync(
            user.Email,
            permissions,
            TimeSpan.FromSeconds(expireSeconds));
    }

    private static LoginResponseDTO BuildLoginResponse(string? accessToken, AppUser user) => new()
    {
        AccessToken = accessToken,
        User = new UserLoginDto
        {
            Id = user.Id,
            Email = user.Email,
            Username = user.Username,
            Role = user.Role != null ? new UserLoginDto.RoleDto
            {
                Id = user.Role.Id,
                Name = user.Role.Name ?? "",
                Permissions = user.Role.Permissions?.Select(p => new UserLoginDto.PermissionDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    ApiPath = p.ApiPath,
                    Method = p.Method,
                    Module = p.Module,
                }).ToList() ?? new()
            } : null
        }
    };

    // OTP
    /// <summary>
    /// Verify OTP to activate the account.
    /// </summary>
    public async Task VerifyEmailAsync(VerifyEmailRequest request)
    {
        // Retrieve the OTP from Redis (normalize to lowercase to match the key used when sending it).
        var cachedOtp = await _cache.GetAsync<string>($"otp:register:{request.Email.ToLowerInvariant()}");

        if (string.IsNullOrEmpty(cachedOtp))
            throw new BadRequestException("The OTP has expired or does not exist. Please request a new one.");

        if (cachedOtp != request.OtpCode)
            throw new BadRequestException("The OTP is incorrect.");

        // Find the user with a pending status (`IsEmailVerified = false`).
        var user = await _userRepo.GetByEmailAsync(request.Email)
            ?? throw new NotFoundException("No account awaiting verification was found.");

        if (user.IsEmailVerified)
            throw new BadRequestException("This account has already been verified.");

        // Activate the account
        user.IsEmailVerified = true;
        user.UpdatedAt = DateTime.UtcNow;
        _userRepo.Update(user);
        await _userRepo.SaveChangesAsync();

        // Delete the used OTP.
        await _cache.RemoveAsync($"otp:register:{request.Email.ToLowerInvariant()}");
    }

    /// <summary>
    /// Send an OTP to reset the password (Forgot Password).
    /// </summary>
    public async Task SendOtpResetPasswordAsync(SendOtpRequest request)
    {
        var user = await _userRepo.GetByEmailAsync(request.Email)
            ?? throw new NotFoundException("No account was found with this email address.");

        if (!user.IsEmailVerified)
            throw new BadRequestException("The account's email address has not been verified.");

        var otp = GenerateOtp();

        await _cache.SetAsync($"otp:reset:{request.Email.ToLowerInvariant()}", otp, TimeSpan.FromMinutes(5));

        await _publishEndpoint.Publish(new OtpRequestedEvent
        {
            Email = request.Email,
            OtpCode = otp,
            OtpType = "RESET_PASSWORD"
        });


        await _userRepo.SaveChangesAsync();
    }

    /// <summary>
    /// Reset the password after OTP verification.
    /// </summary>
    public async Task ResetPasswordAsync(ResetPasswordRequest request)
    {
        var cachedOtp = await _cache.GetAsync<string>($"otp:reset:{request.Email.ToLowerInvariant()}");

        if (string.IsNullOrEmpty(cachedOtp))
            throw new BadRequestException("The OTP has expired or does not exist. Please request a new one.");

        if (cachedOtp != request.OtpCode)
            throw new BadRequestException("The OTP is incorrect.");

        var user = await _userRepo.GetByEmailAsync(request.Email)
            ?? throw new NotFoundException("Account not found.");

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        user.RefreshToken = null;
        user.UpdatedAt = DateTime.UtcNow;
        _userRepo.Update(user);
        await _userRepo.SaveChangesAsync();

        _httpContextAccessor.HttpContext?.Response.Cookies.Delete("refresh_token");

        // Delete the used OTP
        await _cache.RemoveAsync($"otp:reset:{request.Email.ToLowerInvariant()}");
    }

    /// <summary>
    /// Resend OTP.
    /// If the old code is still valid in Redis (resend the existing code without generating a new one).
    /// If it has expired (generate and store a new code, then send the email).
    /// </summary>
    public async Task ResendOtpAsync(SendOtpRequest request, string otpType)
    {
        var redisKey = otpType == "REGISTER"
            ? $"otp:register:{request.Email.ToLowerInvariant()}"
            : $"otp:reset:{request.Email.ToLowerInvariant()}";

        // Check whether the OTP still exists in Redis.
        var existingOtp = await _cache.GetAsync<string>(redisKey);

        string otp;
        if (!string.IsNullOrEmpty(existingOtp))
        {
            // If the old OTP is still valid (resend the same code).
            otp = existingOtp;
        }
        else
        {
            // If the OTP has expired (generate and store a new OTP).
            otp = GenerateOtp();
            await _cache.SetAsync(redisKey, otp, TimeSpan.FromMinutes(5));
        }

        // Publish an event to send the email (whether the OTP is old or newly generated).
        await _publishEndpoint.Publish(new OtpRequestedEvent
        {
            Email = request.Email,
            OtpCode = otp,
            OtpType = otpType
        });

        // SaveChanges is required for the MassTransit Outbox to flush messages to RabbitMQ.
        // (The Register flow works because SaveChanges is called after Publish.)
        await _userRepo.SaveChangesAsync();
    }

    private static string GenerateOtp()
    {
        return RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
    }
}
