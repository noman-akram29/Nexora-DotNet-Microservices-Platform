using System.ComponentModel.DataAnnotations;
using PaymentService.Utils.Enum;

namespace PaymentService.Models.Request;

/// <summary>
/// Filter parameters + pagination for GET /api/payments
/// </summary>
public class PaymentFilterRequest : IValidatableObject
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

    /// <summary>Filter by specific order</summary>
    public Guid? OrderId { get; set; }

    /// <summary>Filter by specific customer</summary>
    public Guid? CustomerId { get; set; }

    /// <summary>Filter by payment method</summary>
    public PaymentMethod? Method { get; set; }

    /// <summary>Filter by transaction status</summary>
    public PaymentStatus? Status { get; set; }

    public string? SortBy { get; set; }
    public bool IsDescending { get; set; } = true;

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

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FromDate.HasValue && ToDate.HasValue && FromDate.Value > ToDate.Value)
        {
            yield return new ValidationResult(
                "FromDate must be earlier than or equal to ToDate.",
                new[] { nameof(FromDate), nameof(ToDate) });
        }
    }}
