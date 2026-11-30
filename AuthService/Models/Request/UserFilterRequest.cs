using System.ComponentModel.DataAnnotations;
namespace AuthService.Models.Request;

public class UserFilterRequest
{
    private int _pageSize = 10;
    private const int MaxPageSize = 100;

    [Range(1, int.MaxValue)]

    public int PageNumber { get; set; } = 1;
    [Range(1, int.MaxValue)]
    public int PageSize
    {
        get => _pageSize;
        set => _pageSize = (value > MaxPageSize) ? MaxPageSize : value;
    }

    /// <summary>Search by username or email.</summary>
    public string? SearchTerm { get; set; }

    /// <summary>Filter by active status.</summary>
    public bool? IsActive { get; set; }

    /// <summary>Filter by Role ID.</summary>
    public Guid? RoleId { get; set; }

    public string? SortBy { get; set; }
    public bool IsDescending { get; set; } = false;
}
