using System.ComponentModel.DataAnnotations;

namespace AuthService.Models.Request;

/// <summary>Admin updates user information.</summary>
public class UpdateUserRequest
{
    [Required(ErrorMessage = "Username is required.")]
    [MaxLength(100)]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Email is invalid.")]
    public string Email { get; set; } = string.Empty;

    /// <summary>If null → keep the existing Role unchanged.</summary>
    public Guid? RoleId { get; set; }

    public bool IsActive { get; set; } = true;
}
