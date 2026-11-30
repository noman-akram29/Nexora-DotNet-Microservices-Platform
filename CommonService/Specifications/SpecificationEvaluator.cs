using Microsoft.EntityFrameworkCore;

namespace CommonService.Specifications;

/// <summary>
/// Specification evaluation set — translate ISpecification to IQueryable.
/// Attach Criteria, Include, OrderBy, Paging to EF Core query.
/// </summary>
public class SpecificationEvaluator<T> where T : class
{
    public static IQueryable<T> GetQuery(IQueryable<T> inputQuery, ISpecification<T> spec)
    {
        var query = inputQuery;

       // 1. Apply WHERE
        if (spec.Criteria != null)
        {
            query = query.Where(spec.Criteria);
        }

        // 2. Apply INCLUDE (JOIN related table)
        query = spec.Includes.Aggregate(query, (current, include) => current.Include(include));

       // 3. Apply ORDER BY
        if (spec.OrderBy != null)
        {
            query = query.OrderBy(spec.OrderBy);
        }
        else if (spec.OrderByDescending != null)
        {
            query = query.OrderByDescending(spec.OrderByDescending);
        }

        // 4. Apply PAGING (Skip & Take)
        if (spec.IsPagingEnabled)
        {
            query = query.Skip(spec.Skip).Take(spec.Take);
        }

        return query;
    }
}
