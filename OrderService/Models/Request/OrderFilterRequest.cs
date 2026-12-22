using System.ComponentModel.DataAnnotations;
using CommonService.Common;
using OrderService.Utils.Enums;

namespace OrderService.Models.Request;

/// <summary>
/// DTO contains filter parameters + pagination for GET /api/orders.
/// Attached to the query string: ?pageNumber=1&pageSize=10&status=Processing
/// </summary>
public class OrderFilterRequest : IValidatableObject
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

   // Specific filter conditions of Order
    public Guid? CustomerId { get; set; }
    public OrderStatus? Status { get; set; }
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
    public string? SearchTerm { get; set; }

    // Sorting
    public string? SortBy { get; set; }
    public bool IsDescending { get; set; } = true;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FromDate.HasValue && ToDate.HasValue && FromDate.Value > ToDate.Value)
        {
            yield return new ValidationResult(
                "FromDate must be earlier than or equal to ToDate.",
                new[] { nameof(FromDate), nameof(ToDate) });
        }
    }}
