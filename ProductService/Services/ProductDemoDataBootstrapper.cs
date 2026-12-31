using Microsoft.EntityFrameworkCore;
using ProductService.Data;
using ProductService.Models.Request;
using ProductService.Repository.Interface;
using ProductService.Services.Interface;
using ProductService.Utils.Enum;

namespace ProductService.Services;

public static class ProductDemoDataBootstrapper
{
    private sealed record DemoProduct(
        string Category, string Name, string Sku, string Description,
        decimal CostPrice, decimal Price, int Stock, string Unit,
        int LowStockThreshold, bool Discontinued = false);

    private static readonly DemoProduct[] Products =
    [
        new("Shirts", "Classic Oxford Shirt", "NEX-DEMO-001", "Cotton Oxford shirt, regular fit, white", 18, 32, 45, "piece", 8),
        new("Shirts", "Slim Fit Formal Shirt", "NEX-DEMO-002", "Slim fit formal shirt, light blue", 22, 39, 30, "piece", 6),
        new("Shirts", "Linen Summer Shirt", "NEX-DEMO-003", "Breathable linen shirt for summer", 25, 44, 0, "piece", 5),
        new("Shirts", "Checked Casual Shirt", "NEX-DEMO-004", "Long sleeve checked casual shirt", 20, 36, 18, "piece", 5, true),

        new("T-Shirts", "Essential Crew Neck Tee", "NEX-DEMO-005", "Everyday cotton crew neck T-shirt, black", 8, 16, 100, "piece", 15),
        new("T-Shirts", "Graphic Print T-Shirt", "NEX-DEMO-006", "Printed casual T-shirt, relaxed fit", 10, 21, 65, "piece", 10),
        new("T-Shirts", "Premium Polo T-Shirt", "NEX-DEMO-007", "Cotton polo shirt with button placket", 14, 27, 0, "piece", 8),
        new("T-Shirts", "Performance Sports Tee", "NEX-DEMO-008", "Lightweight moisture-wicking sports T-shirt", 12, 24, 40, "piece", 8, true),

        new("Jeans", "Classic Straight Jeans", "NEX-DEMO-009", "Mid-wash straight-fit denim jeans", 28, 49, 35, "piece", 6),
        new("Jeans", "Slim Fit Denim", "NEX-DEMO-010", "Dark blue slim-fit stretch denim", 30, 55, 22, "piece", 5),
        new("Jeans", "Relaxed Fit Jeans", "NEX-DEMO-011", "Relaxed-fit casual denim jeans", 27, 48, 0, "piece", 5),
        new("Jeans", "Black Skinny Jeans", "NEX-DEMO-012", "Black stretch denim skinny jeans", 26, 46, 14, "piece", 4, true),

        new("Trousers", "Formal Dress Trousers", "NEX-DEMO-013", "Tailored formal trousers, charcoal", 24, 45, 28, "piece", 6),
        new("Trousers", "Cotton Chino Pants", "NEX-DEMO-014", "Casual cotton chinos, beige", 21, 40, 50, "piece", 8),
        new("Trousers", "Jogger Pants", "NEX-DEMO-015", "Comfort-fit fleece jogger pants", 17, 33, 0, "piece", 5),

        new("Jackets", "Classic Denim Jacket", "NEX-DEMO-016", "Button-front denim jacket, blue", 38, 69, 16, "piece", 4),
        new("Jackets", "Lightweight Windbreaker", "NEX-DEMO-017", "Water-resistant lightweight windbreaker", 32, 59, 12, "piece", 4),
        new("Jackets", "Puffer Winter Jacket", "NEX-DEMO-018", "Insulated padded winter jacket", 48, 89, 9, "piece", 3, true),

        new("Shoes", "Everyday Running Shoes", "NEX-DEMO-019", "Lightweight mesh running shoes", 35, 65, 32, "pair", 6),
        new("Shoes", "Leather Formal Shoes", "NEX-DEMO-020", "Classic lace-up formal shoes", 42, 79, 20, "pair", 5),
        new("Shoes", "Casual Canvas Sneakers", "NEX-DEMO-021", "Low-top canvas casual sneakers", 22, 42, 0, "pair", 5),
        new("Shoes", "Classic Slip-On Shoes", "NEX-DEMO-022", "Comfortable everyday slip-on shoes", 19, 37, 11, "pair", 4, true),

        new("Accessories", "Leather Wallet", "NEX-DEMO-023", "Compact bifold genuine leather wallet", 12, 25, 55, "piece", 10),
        new("Accessories", "Canvas Belt", "NEX-DEMO-024", "Adjustable woven canvas belt", 7, 15, 0, "piece", 8),
        new("Accessories", "Everyday Baseball Cap", "NEX-DEMO-025", "Adjustable cotton baseball cap", 6, 14, 24, "piece", 6, true)
    ];

    public static async Task SeedIfEmptyAsync(
        ProductDbContext db,
        ICategoryRepository categoryRepository,
        ICategoryService categoryService,
        IProductService productService)
    {
        if (await db.Products.IgnoreQueryFilters().AnyAsync())
        {
            Console.WriteLine(
                "[ProductDemoDataBootstrapper] Existing products found; demo catalog seeding skipped.");
            return;
        }

        await ProductCategoryBootstrapper.SeedAsync(
            categoryRepository,
            categoryService);
        await SeedAsync(db, productService);
    }

    public static async Task SeedAsync(
        ProductDbContext db,
        IProductService productService)
    {
        var categories = await db.Categories
            .AsNoTracking()
            .Where(c => !c.IsDeleted)
            .ToDictionaryAsync(c => c.Name, c => c.Id);

        var missingCategories = Products
            .Select(p => p.Category)
            .Distinct()
            .Where(name => !categories.ContainsKey(name))
            .ToArray();

        if (missingCategories.Length > 0)
        {
            throw new InvalidOperationException(
                $"Cannot seed demo products. Missing categories: {string.Join(", ", missingCategories)}");
        }

        var added = 0;
        var skipped = 0;

        foreach (var item in Products)
        {
            var exists = await db.Products
                .IgnoreQueryFilters()
                .AnyAsync(p => p.SKU == item.Sku);

            if (exists)
            {
                var existing = await db.Products
                    .IgnoreQueryFilters()
                    .FirstAsync(p => p.SKU == item.Sku);

                var expectedStatus = item.Discontinued
                    ? ProductStatus.Discontinued
                    : item.Stock <= 0
                        ? ProductStatus.OutOfStock
                        : ProductStatus.Active;

                if (existing.Status != expectedStatus)
                {
                    existing.Status = expectedStatus;
                    existing.UpdatedAt = DateTime.UtcNow;
                    await db.SaveChangesAsync();
                }

                skipped++;
                continue;
            }

            var created = await productService.CreateProductAsync(
                new CreateProductRequest
                {
                    Name = item.Name,
                    SKU = item.Sku,
                    Description = item.Description,
                    CategoryId = categories[item.Category],
                    CostPrice = item.CostPrice,
                    Price = item.Price,
                    StockQuantity = item.Stock,
                    Unit = item.Unit,
                    LowStockThreshold = item.LowStockThreshold
                });

            if (item.Discontinued)
            {
                var trackedProduct = await db.Products
                    .IgnoreQueryFilters()
                    .FirstAsync(p => p.Id == created.Id);

                trackedProduct.Status = ProductStatus.Discontinued;
                trackedProduct.UpdatedAt = DateTime.UtcNow;

                await db.SaveChangesAsync();
            }

            added++;
        }

        Console.WriteLine(
            $"[ProductDemoDataBootstrapper] Added {added} products; skipped {skipped} existing products.");
    }
}
