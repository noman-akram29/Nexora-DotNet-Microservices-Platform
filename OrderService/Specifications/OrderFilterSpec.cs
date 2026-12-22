using System.Linq.Expressions;
using CommonService.Specifications;
using OrderService.Models;
using OrderService.Utils.Enums;

namespace OrderService.Specifications;

/// <summary>
/// Specification to filter and paginate the order list.
/// All WHERE, ORDER BY, PAGING logic is contained neatly in the constructor.
/// </summary>
public class OrderFilterSpec : BaseSpecification<Order>
{
    public OrderFilterSpec(
        Guid? customerId,
        OrderStatus? status,
        DateTime? fromDate,
        DateTime? toDate,
        string? searchTerm,
        string? sortBy,
        bool isDescending,
        int pageNumber,
        int pageSize)
        : base(o =>
            (!customerId.HasValue || o.CustomerId == customerId.Value) &&
            (!status.HasValue || o.Status == status.Value) &&
            (!fromDate.HasValue || o.CreatedAt >= fromDate.Value) &&
            (!toDate.HasValue || o.CreatedAt <= toDate.Value) &&
            (string.IsNullOrEmpty(searchTerm) ||
                o.CustomerName.ToLower().Contains(searchTerm.ToLower()) ||
                o.CustomerPhone.Contains(searchTerm)))
    {
        // Include the OrderItems table
        AddInclude(o => o.Items);

       // ===== Dynamic Sorting using Dictionary =====
       // Want to add a new sort field? Just add one line to the dictionary!
        var sortMappings = new Dictionary<string, Expression<Func<Order, object>>>
        {
            ["createdAt"]    = o => o.CreatedAt,
            ["customername"] = o => o.CustomerName,
            ["status"]       = o => o.Status,
            ["shippingfee"]  = o => o.ShippingFee,
            // Add as many fields as you want:
            // ["paymentmethod"] = o => o.PaymentMethod,
            // ["customerphone"] = o => o.CustomerPhone,
        };

        var sortKey = (sortBy ?? "createdAt").ToLower();
        var sortExpression = sortMappings.GetValueOrDefault(sortKey, sortMappings["createdAt"]);

        if (isDescending)
            AddOrderByDescending(sortExpression);
        else
            AddOrderBy(sortExpression);

        // Paging
        ApplyPaging((pageNumber - 1) * pageSize, pageSize);
    }
}

/// <summary>
/// Specification to count the total number of orders (no need for paging, just need the WHERE)
/// </summary>
public class OrderFilterCountSpec : BaseSpecification<Order>
{
    public OrderFilterCountSpec(
        Guid? customerId,
        OrderStatus? status,
        DateTime? fromDate,
        DateTime? toDate,
        string? searchTerm)
        : base(o =>
            (!customerId.HasValue || o.CustomerId == customerId.Value) &&
            (!status.HasValue || o.Status == status.Value) &&
            (!fromDate.HasValue || o.CreatedAt >= fromDate.Value) &&
            (!toDate.HasValue || o.CreatedAt <= toDate.Value) &&
            (string.IsNullOrEmpty(searchTerm) ||
                o.CustomerName.ToLower().Contains(searchTerm.ToLower()) ||
                o.CustomerPhone.Contains(searchTerm)))
    {
    }
}
