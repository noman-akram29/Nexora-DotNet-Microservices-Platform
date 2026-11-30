using AuthService.Models.Request;
using AuthService.Models.Response;

namespace AuthService.Services.Interface;

public interface IAuthService
{
    Task<LoginResponseDTO> LoginAsync(LoginRequestDTO request);
    Task<RegisterResponseDTO> RegisterAsync(RegisterRequestDTO request);
    Task<LoginResponseDTO> GetAccountAsync(string email);
    Task<LoginResponseDTO> RefreshTokenAsync(string refreshToken);
    Task LogoutAsync(string email);

    // Method to update Account information
    Task UpdateEmailAsync(Guid userId, UpdateEmailRequestDTO request);

    // Users can change their own password (requires confirmation of the old password)
    Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request);

    // ── OTP ──────────────────────────────────────────────────────────────────
    /// <summary>Verify OTP to activate the account after registration.</summary>
    Task VerifyEmailAsync(VerifyEmailRequest request);

    /// <summary>Send an OTP to reset the password.</summary>
    Task SendOtpResetPasswordAsync(SendOtpRequest request);

    /// <summary>Set a new password after OTP verification.</summary>
    Task ResetPasswordAsync(ResetPasswordRequest request);

    /// <summary>Resend OTP: if the old code is still valid in Redis, resend it; otherwise, generate a new code.</summary>
    Task ResendOtpAsync(SendOtpRequest request, string otpType);
}