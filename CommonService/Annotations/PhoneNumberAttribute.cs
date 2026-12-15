using System.ComponentModel.DataAnnotations;

namespace CommonService.Annotations;

/// <summary>
/// Country-neutral phone validation for national and international formats.
/// Allows digits, an optional leading plus, spaces, parentheses, dots and hyphens;
/// requires 7-15 digits.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class PhoneNumberAttribute : ValidationAttribute
{
    public override bool IsValid(object? value)
    {
        if (value is null) return true; // Use [Required] separately when mandatory.
        var phone = value.ToString();
        if (string.IsNullOrWhiteSpace(phone)) return true;
        if (phone.Length > 20 || phone.Count(char.IsDigit) is < 7 or > 15) return false;

        for (var i = 0; i < phone.Length; i++)
        {
            var character = phone[i];
            if (char.IsDigit(character) || character is ' ' or '(' or ')' or '.' or '-') continue;
            if (character == '+' && i == 0) continue;
            return false;
        }
        return true;
    }
}
