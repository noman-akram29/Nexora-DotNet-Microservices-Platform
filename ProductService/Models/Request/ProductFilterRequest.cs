using System.ComponentModel.DataAnnotations;
using ProductService.Utils.Enum;

namespace ProductService.Models.Request;

/// <summary>
/// Filter parameters + pagination for GET /api/v1/products
/// </summary>
public class ProductFilterRequest : IValidatableObject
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

    /// <summary>Search by Name or SKU Code (according to Impl.md)</summary>
    public string? SearchTerm { get; set; }

    /// <summary>Filter by product type (category)</summary>
    public Guid? CategoryId { get; set; }

    /// <summary>Filter by Status (Selling / Not Selling / Out of Stock)</summary>
    public ProductStatus? Status { get; set; }

    // Sorting
    public string? SortBy { get; set; }
    public bool IsDescending { get; set; } = false;

    // Date Range Filter
    private DateTime? _fromDate;
    private DateTime? _toDate;

    public DateTime? FromDate
    {
        get => _fromDate;
        set => _fromDate = NormalizeDateToUtc(value);
    }

    public DateTime? ToDate
    {
        get => _toDate;
        set => _toDate = NormalizeDateToUtc(value);
    }

    private static DateTime? NormalizeDateToUtc(DateTime? value)
    {
        if (!value.HasValue)
            return null;

        var date = value.Value;

        return date.Kind switch
        {
            DateTimeKind.Utc => date,
            DateTimeKind.Local => date.ToUniversalTime(),
            _ => DateTime.SpecifyKind(date, DateTimeKind.Utc)
        };
    }

    /// <summary>Includes deleted records (Soft Delete)</summary>
    public bool IncludeDeleted { get; set; } = false;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FromDate.HasValue && ToDate.HasValue && FromDate.Value > ToDate.Value)
        {
            yield return new ValidationResult(
                "FromDate must be earlier than or equal to ToDate.",
                new[] { nameof(FromDate), nameof(ToDate) });
        }
    }}
