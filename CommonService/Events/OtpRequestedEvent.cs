using CommonService.Interfaces;

namespace CommonService.Events;

/// <summary>
/// Event published by AuthService to request OTP email delivery.
/// NotificationService consumes this to send the OTP email.
/// </summary>
public class OtpRequestedEvent : IEvent
{
    /// <summary>Recipient's email.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>6-digit OTP code.</summary>
    public string OtpCode { get; set; } = string.Empty;

    /// <summary>"REGISTER" or "RESET_PASSWORD"</summary>
    public string OtpType { get; set; } = string.Empty;

    public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;
}
