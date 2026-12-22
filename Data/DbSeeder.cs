using Microsoft.EntityFrameworkCore;
using SportZone.Api.Models;

namespace SportZone.Api.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        if (!await db.Categories.AnyAsync())
        {
            var apparel = new Category { Name = "Apparel", ImageUrl = "/assets/apparel.jpg" };
            var footwear = new Category { Name = "Footwear", ImageUrl = "/assets/shoes.jpg" };
            var fitness = new Category { Name = "Fitness", ImageUrl = "/assets/dumbbells.jpg" };

            db.Categories.AddRange(apparel, footwear, fitness);
            await db.SaveChangesAsync();
        }

        if (await db.Products.AnyAsync())
            return;

        var categoryList = await db.Categories.ToListAsync();
        if (categoryList.Count == 0)
            return;

        var categories = categoryList
            .GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);

        int ResolveCategoryId(params string[] candidates)
        {
            foreach (var key in candidates)
            {
                if (categories.TryGetValue(key, out var id))
                    return id;
            }

            return categoryList[0].Id;
        }

        var products = new List<Product>
        {
            new()
            {
                Name = "Pro Training Tee",
                CategoryId = ResolveCategoryId("Apparel", "ملابس رياضية"),
                Price = 49.00m,
                ImageUrl = "/assets/hero.png",
                Description = "Breathable athletic shirt for daily workouts.",
                StockQuantity = 30
            },
            new()
            {
                Name = "Running Shoes X1",
                CategoryId = ResolveCategoryId("Footwear", "أحذية رياضية"),
                Price = 119.00m,
                ImageUrl = "/assets/shoes.jpg",
                Description = "Lightweight daily trainer.",
                StockQuantity = 15
            },
            new()
            {
                Name = "Gym Dumbbells Pair",
                CategoryId = ResolveCategoryId("Fitness", "معدات جيم"),
                Price = 84.50m,
                ImageUrl = "/assets/dumbbells.jpg",
                Description = "Adjustable pair for strength training.",
                StockQuantity = 20
            }
        };

        db.Products.AddRange(products);
        await db.SaveChangesAsync();
    }
}