namespace AuthService.Models.Response;

/// <summary>Lightweight DTO for dropdown/select — contains only Id and Name.</summary>
public class RoleDropdownDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
