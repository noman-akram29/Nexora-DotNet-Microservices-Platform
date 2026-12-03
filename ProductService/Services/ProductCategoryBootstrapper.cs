using ProductService.Models.Request;
using ProductService.Repository.Interface;
using ProductService.Services.Interface;

namespace ProductService.Services;

public static class ProductCategoryBootstrapper
{
    private static readonly (string Name, string Description)[] Categories =
    [
        ("Shirts", "Formal and casual shirts"),
        ("T-Shirts", "Casual and everyday T-shirts"),
        ("Jeans", "Denim jeans and casual denim wear"),
        ("Trousers", "Formal and casual trousers"),
        ("Jackets", "Jackets and outerwear"),
        ("Shoes", "Casual and formal footwear"),
        ("Accessories", "Fashion accessories and add-ons")
    ];

    public static async Task SeedAsync(
        ICategoryRepository categoryRepository,
        ICategoryService categoryService)
    {
        var added = 0;

        foreach (var item in Categories)
        {
            // Includes soft-deleted categories; never recreate an existing name.
            if (await categoryRepository.NameExistsAsync(item.Name))
                continue;

            await categoryService.CreateCategoryAsync(new CreateCategoryRequest
            {
                Name = item.Name,
                Description = item.Description
            });

            added++;
        }

        Console.WriteLine(
            $"[ProductCategoryBootstrapper] Added {added} categories.");
    }
}
