using SportZone.Api.Models;

namespace SportZone.Api.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        if (db.Products.Any()) return;

        db.Products.AddRange(
            new Product
            {
                Name = "Pro Match Football",
                Category = "Football",
                Price = 49.99m,
                Image = "/assets/football.jpg",
                Description = "Official size 5 match ball.",
                StockQuantity = 25
            },
            new Product
            {
                Name = "Running Shoes X1",
                Category = "Footwear",
                Price = 119.00m,
                Image = "/assets/shoes.jpg",
                Description = "Lightweight daily trainer.",
                StockQuantity = 15
            },
            new Product
            {
                Name = "Gym Dumbbells Pair",
                Category = "Fitness",
                Price = 84.50m,
                Image = "/assets/dumbbells.jpg",
                Description = "Rubber-coated hex dumbbells.",
                StockQuantity = 10
            }
        );

        await db.SaveChangesAsync();
    }
}