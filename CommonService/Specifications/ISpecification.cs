using System.Linq.Expressions;

namespace CommonService.Specifications;

/// <summary>
/// Core interface of the Specification Pattern.
/// Encapsulates all conditions: WHERE, ORDER BY, INCLUDE, PAGING.
/// </summary>
public interface ISpecification<T>
{
    // WHERE clause - Filter condition
    Expression<Func<T, bool>>? Criteria { get; }

    // INCLUDE - Tables related that need to be joined
    List<Expression<Func<T, object>>> Includes { get; }

    // ORDER BY
    Expression<Func<T, object>>? OrderBy { get; }
    Expression<Func<T, object>>? OrderByDescending { get; }

    // PAGING
    int Skip { get; }
    int Take { get; }
    bool IsPagingEnabled { get; }
}
