using System.ComponentModel.DataAnnotations;
using CommonService.Annotations;

namespace AggregatorService.Models.Request;

public class UpdateProfileAggregatedRequest : IValidatableObject
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    public string? CurrentPassword { get; set; }

    [MinLength(6)]
    public string? NewPassword { get; set; }

    [Required]
    [MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [PhoneNumber(ErrorMessage = "Phone number must contain 7-15 digits and use only standard phone-number characters.")]
    [MaxLength(20)]
    public string Phone { get; set; } = string.Empty;

    [MaxLength(255)]
    public string? Address { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var hasCurrentPassword = !string.IsNullOrWhiteSpace(CurrentPassword);
        var hasNewPassword = !string.IsNullOrWhiteSpace(NewPassword);

        if (hasCurrentPassword != hasNewPassword)
        {
            yield return new ValidationResult(
                "CurrentPassword and NewPassword must be provided together.",
                new[] { nameof(CurrentPassword), nameof(NewPassword) });
        }
    }
}
