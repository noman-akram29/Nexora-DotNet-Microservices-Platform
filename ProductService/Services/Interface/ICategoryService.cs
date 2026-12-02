using CommonService.Common;
using ProductService.Models.Request;
using ProductService.Models.Response;

namespace ProductService.Services.Interface;

public interface ICategoryService
{
    /// <summary>Get a paginated and filtered category list</summary>
    Task<ResultPaginationDto<CategoryResponse>> GetAllCategoriesAsync(CategoryFilterRequest request);

    /// <summary>Get the list of categories for the dropdown (including only Id and Name, no pagination)</summary>
    Task<List<CategoryDropdownResponse>> GetCategoryDropdownAsync();

    /// <summary>Get the details of a category by ID</summary>
    Task<CategoryResponse> GetCategoryByIdAsync(Guid id);

    /// <summary>Create new category</summary>
    Task<CategoryResponse> CreateCategoryAsync(CreateCategoryRequest request);

    /// <summary>Update category</summary>
    Task<CategoryResponse> UpdateCategoryAsync(Guid id, UpdateCategoryRequest request);

    /// <summary>Soft delete category</summary>
    Task DeleteCategoryAsync(Guid id);

    /// <summary>Restore the soft-deleted category</summary>
    Task RestoreCategoryAsync(Guid id);
}
