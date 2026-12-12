using System.ComponentModel.DataAnnotations;
using CommonService.Annotations;

namespace CustomerService.Models.Request;

public class UpdateCustomerRequest
{
    [Required(ErrorMessage = "Full name is required.")]
    [MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Phone number is required.")]
    [PhoneNumber(ErrorMessage = "Phone number must contain 7-15 digits and use only standard phone-number characters.")]
    [MaxLength(20)]
    public string Phone { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Email address is invalid.")]
    [MaxLength(100)]
    public string Email { get; set; } = string.Empty;

    [MaxLength(255)]
    public string Address { get; set; } = string.Empty;

    /// <summary>New avatar URL (leave empty if not changing the image).</summary>
    [MaxLength(500)]
    public string? AvatarUrl { get; set; }
}
