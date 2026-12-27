using Microsoft.EntityFrameworkCore;

namespace FoodOrder.Api;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<MenuItem> MenuItems => Set<MenuItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderLine> OrderLines => Set<OrderLine>();
}

public static class SeedData
{
    public static void Initialize(AppDbContext db)
    {
        if (db.MenuItems.Any()) return;
        db.Categories.AddRange(
            new Category { Id = 1, Name = "Mains", SortOrder = 1 },
            new Category { Id = 2, Name = "Catering Packages", SortOrder = 2 });
        db.MenuItems.AddRange(
            new MenuItem { CategoryId = 1, Name = "Tandoori Chicken Pizza (XL)", Description = "Tandoori chicken, peppers, onions", Price = 25.99m },
            new MenuItem { CategoryId = 1, Name = "Tandoori Paneer Pizza (XL)", Description = "Tandoori paneer, peppers, onions", Price = 25.99m, DietaryTags = "vegetarian" },
            new MenuItem { CategoryId = 1, Name = "Butter Chicken + Naan", Description = "Creamy tomato curry", Price = 16.99m },
            new MenuItem { CategoryId = 2, Name = "Catering: Classic Indian (per person)", Description = "2 curries, rice, naan, salad, dessert", Price = 18.99m, IsCateringPackage = true, MinGuests = 20 },
            new MenuItem { CategoryId = 2, Name = "Catering: Pizza Party (per person)", Description = "Assorted pizzas, wings, salad, drinks", Price = 14.99m, IsCateringPackage = true, MinGuests = 15 });
        db.SaveChanges();
    }
}
