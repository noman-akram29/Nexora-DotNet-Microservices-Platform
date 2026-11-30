namespace CommonService.Common;

/// <summary>
/// Standard DTO for paginated responses — Generic for type-safety.
/// Used commonly across all microservices.
/// </summary>
public class ResultPaginationDto<T>
{
    public MetaInfo? Meta { get; set; }
    public IReadOnlyList<T>? Result { get; set; }

    public ResultPaginationDto(IReadOnlyList<T> items, int page, int pageSize, int totalRecords)
    {
        Meta = new MetaInfo
        {
            Page = page,
            PageSize = pageSize,
            Total = totalRecords,
            Pages = (int)Math.Ceiling(totalRecords / (double)pageSize)
        };
        Result = items;
    }

    public class MetaInfo
    {
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int Pages { get; set; }
        public long Total { get; set; }
    }
}