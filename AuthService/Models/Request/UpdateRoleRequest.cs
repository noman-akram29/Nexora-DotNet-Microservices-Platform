using System.ComponentModel.DataAnnotations;

namespace AuthService.Models.Request;

public class UpdateRoleRequest
{
    [Required(ErrorMessage = "Role name is required.")]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>If null → do not change permissions. If a list is provided → replace all permissions.</summary>
    public List<Guid>? PermissionIds { get; set; }
}
