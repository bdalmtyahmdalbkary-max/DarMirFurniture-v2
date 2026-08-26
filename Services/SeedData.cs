using DarMirFurniture.Data;
using DarMirFurniture.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DarMirFurniture.Services;

/// <summary>
/// Creates the initial roles, users and catalog content. Every step is
/// idempotent, so running the application multiple times never produces
/// duplicate roles, users, categories, brands, products, orders or reviews.
/// Foreign keys are resolved from the actually generated identity values
/// instead of hard coded numbers, which keeps the seeding valid on any
/// freshly created database.
/// </summary>
public static class SeedData
{
    private const string AdminEmail = "admin@darmir.com";
    private const string AdminPassword = "Admin@123";
    private const string CustomerEmail = "customer@darmir.com";
    private const string CustomerPassword = "Customer@123";

    public static async Task InitializeAsync(IServiceProvider serviceProvider)
    {
        var context = serviceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        // Program.cs already applied migrations; calling it here as well is
        // harmless and keeps the seeder usable in isolation (e.g. tests).
        await context.Database.MigrateAsync();

        await SeedRolesAsync(roleManager);
        var admin = await SeedUserAsync(userManager, new ApplicationUser
        {
            UserName = AdminEmail,
            Email = AdminEmail,
            FirstName = "Admin",
            LastName = "DarMir",
            Phone = "0500000000",
            City = "Riyadh",
            Address = "King Fahd Road, Riyadh",
            EmailConfirmed = true,
            IsActive = true
        }, AdminPassword, "Admin");

        var customer = await SeedUserAsync(userManager, new ApplicationUser
        {
            UserName = CustomerEmail,
            Email = CustomerEmail,
            FirstName = "Ahmed",
            LastName = "Customer",
            Phone = "0511111111",
            City = "Jeddah",
            Address = "Palestine Street, Jeddah",
            EmailConfirmed = true,
            IsActive = true
        }, CustomerPassword, "Customer");

        _ = admin; // The admin account is only required for authentication.

        var categories = await SeedCategoriesAsync(context);
        var brands = await SeedBrandsAsync(context);
        var products = await SeedProductsAsync(context, categories, brands);
        await SeedProductImagesAsync(context, products);
        await SeedSampleOrderAsync(context, customer, products);
        await SeedSampleReviewsAsync(context, customer, products);
    }

    /// <summary>Creates the Admin and Customer roles when missing.</summary>
    private static async Task SeedRolesAsync(RoleManager<IdentityRole> roleManager)
    {
        string[] roles = { "Admin", "Customer" };
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }
    }

    /// <summary>
    /// Creates a user with a properly hashed password when the e-mail is not
    /// registered yet, and guarantees the role assignment in both cases.
    /// </summary>
    private static async Task<ApplicationUser?> SeedUserAsync(
        UserManager<ApplicationUser> userManager,
        ApplicationUser template,
        string password,
        string role)
    {
        var existing = await userManager.FindByEmailAsync(template.Email!);
        if (existing != null)
        {
            if (!await userManager.IsInRoleAsync(existing, role))
            {
                await userManager.AddToRoleAsync(existing, role);
            }
            return existing;
        }

        var result = await userManager.CreateAsync(template, password);
        if (!result.Succeeded)
        {
            return null;
        }

        await userManager.AddToRoleAsync(template, role);
        return template;
    }

    /// <summary>Seeds the furniture categories and returns them by name.</summary>
    private static async Task<Dictionary<string, Category>> SeedCategoriesAsync(ApplicationDbContext context)
    {
        if (!await context.Categories.AnyAsync())
        {
            var newCategories = new List<Category>
            {
                new() { Name = "Living Room", Description = "Luxury living room furniture", IsActive = true, DisplayOrder = 1 },
                new() { Name = "Bedroom", Description = "Premium bedroom furniture", IsActive = true, DisplayOrder = 2 },
                new() { Name = "Dining Room", Description = "Elegant dining room sets", IsActive = true, DisplayOrder = 3 },
                new() { Name = "Office Furniture", Description = "Professional office furniture", IsActive = true, DisplayOrder = 4 },
                new() { Name = "Outdoor Furniture", Description = "Durable outdoor furniture", IsActive = true, DisplayOrder = 5 },
                new() { Name = "Lighting", Description = "Designer lighting", IsActive = true, DisplayOrder = 6 },
                new() { Name = "Home Accessories", Description = "Decorative accessories", IsActive = true, DisplayOrder = 7 },
                new() { Name = "Storage", Description = "Cabinets and storage solutions", IsActive = true, DisplayOrder = 8 }
            };
            context.Categories.AddRange(newCategories);
            await context.SaveChangesAsync();
        }

        return await context.Categories.ToDictionaryAsync(c => c.Name, c => c);
    }

    /// <summary>Seeds the brands and returns them by name.</summary>
    private static async Task<Dictionary<string, Brand>> SeedBrandsAsync(ApplicationDbContext context)
    {
        if (!await context.Brands.AnyAsync())
        {
            var newBrands = new List<Brand>
            {
                new() { Name = "DarMir Collection", Description = "Our exclusive luxury collection", IsActive = true },
                new() { Name = "Royal Furniture", Description = "Classic royal designs", IsActive = true },
                new() { Name = "Modern Living", Description = "Contemporary modern furniture", IsActive = true },
                new() { Name = "Artisan Wood", Description = "Handcrafted wooden furniture", IsActive = true },
                new() { Name = "Elegance Home", Description = "Elegant home decor", IsActive = true }
            };
            context.Brands.AddRange(newBrands);
            await context.SaveChangesAsync();
        }

        return await context.Brands.ToDictionaryAsync(b => b.Name, b => b);
    }

    /// <summary>
    /// Seeds the product catalog, wiring category and brand foreign keys from
    /// the previously created entities.
    /// </summary>
    private static async Task<Dictionary<string, Product>> SeedProductsAsync(
        ApplicationDbContext context,
        Dictionary<string, Category> categories,
        Dictionary<string, Brand> brands)
    {
        if (!await context.Products.AnyAsync())
        {
            int? CategoryId(string name) => categories.TryGetValue(name, out var c) ? c.Id : null;
            int? BrandId(string name) => brands.TryGetValue(name, out var b) ? b.Id : null;

            var newProducts = new List<Product>
            {
                new()
                {
                    Name = "Royal Chesterfield Sofa",
                    Description = "A luxurious Chesterfield sofa crafted with genuine leather and solid wood frame. Perfect for elegant living rooms.",
                    Price = 12500,
                    DiscountPrice = 10999,
                    Material = "Genuine Leather",
                    Color = "Brown",
                    Width = 220, Height = 85, Depth = 95, Weight = 65,
                    CategoryId = CategoryId("Living Room"),
                    BrandId = BrandId("DarMir Collection"),
                    StockQuantity = 25, ReorderLevel = 5,
                    IsAvailable = true, IsFeatured = true, IsNew = true
                },
                new()
                {
                    Name = "Modern Walnut Dining Table",
                    Description = "Elegant dining table made from premium walnut wood with a sleek modern design. Seats 8 comfortably.",
                    Price = 8500,
                    Material = "Walnut Wood",
                    Color = "Dark Brown",
                    Width = 200, Height = 76, Depth = 100, Weight = 45,
                    CategoryId = CategoryId("Dining Room"),
                    BrandId = BrandId("Artisan Wood"),
                    StockQuantity = 15, ReorderLevel = 5,
                    IsAvailable = true, IsFeatured = true, IsNew = true
                },
                new()
                {
                    Name = "Velvet King Size Bed",
                    Description = "Luxurious king size bed with velvet upholstery and gold-accented frame. A statement piece for any bedroom.",
                    Price = 15000,
                    DiscountPrice = 13500,
                    Material = "Velvet Fabric",
                    Color = "Gray",
                    Width = 200, Height = 140, Depth = 220, Weight = 80,
                    CategoryId = CategoryId("Bedroom"),
                    BrandId = BrandId("Royal Furniture"),
                    StockQuantity = 10, ReorderLevel = 3,
                    IsAvailable = true, IsFeatured = true, IsNew = false
                },
                new()
                {
                    Name = "Executive Office Desk",
                    Description = "Premium executive desk with oak finish and built-in cable management. Perfect for the modern professional.",
                    Price = 6500,
                    Material = "Oak Wood",
                    Color = "Natural Oak",
                    Width = 180, Height = 76, Depth = 80, Weight = 35,
                    CategoryId = CategoryId("Office Furniture"),
                    BrandId = BrandId("Modern Living"),
                    StockQuantity = 20, ReorderLevel = 5,
                    IsAvailable = true, IsFeatured = false, IsNew = true
                },
                new()
                {
                    Name = "Marble Coffee Table",
                    Description = "Stunning coffee table with natural marble top and gold metal legs. A perfect centerpiece for your living room.",
                    Price = 4500,
                    DiscountPrice = 3999,
                    Material = "Marble & Metal",
                    Color = "White/Gold",
                    Width = 120, Height = 45, Depth = 60, Weight = 25,
                    CategoryId = CategoryId("Living Room"),
                    BrandId = BrandId("Elegance Home"),
                    StockQuantity = 30, ReorderLevel = 8,
                    IsAvailable = true, IsFeatured = true, IsNew = true
                },
                new()
                {
                    Name = "Classic Bookshelf",
                    Description = "Tall bookshelf made from solid wood with adjustable shelves. Combines functionality with elegance.",
                    Price = 3200,
                    Material = "Solid Wood",
                    Color = "Walnut",
                    Width = 100, Height = 200, Depth = 35, Weight = 30,
                    CategoryId = CategoryId("Storage"),
                    BrandId = BrandId("Artisan Wood"),
                    StockQuantity = 18, ReorderLevel = 5,
                    IsAvailable = true, IsFeatured = false, IsNew = false
                },
                new()
                {
                    Name = "Designer Floor Lamp",
                    Description = "Modern floor lamp with adjustable arm and warm LED lighting. Adds ambiance to any room.",
                    Price = 1800,
                    DiscountPrice = 1500,
                    Material = "Metal & Glass",
                    Color = "Black/Gold",
                    Width = 40, Height = 170, Depth = 40, Weight = 8,
                    CategoryId = CategoryId("Lighting"),
                    BrandId = BrandId("Elegance Home"),
                    StockQuantity = 40, ReorderLevel = 10,
                    IsAvailable = true, IsFeatured = false, IsNew = true
                },
                new()
                {
                    Name = "Luxury TV Unit",
                    Description = "Wide TV unit with walnut finish and hidden storage compartments. Supports TVs up to 75 inches.",
                    Price = 5500,
                    Material = "Walnut Wood",
                    Color = "Dark Walnut",
                    Width = 200, Height = 55, Depth = 45, Weight = 40,
                    CategoryId = CategoryId("Living Room"),
                    BrandId = BrandId("Modern Living"),
                    StockQuantity = 12, ReorderLevel = 4,
                    IsAvailable = true, IsFeatured = true, IsNew = false
                }
            };

            context.Products.AddRange(newProducts);
            await context.SaveChangesAsync();
        }

        return await context.Products.ToDictionaryAsync(p => p.Name, p => p);
    }

    /// <summary>
    /// Attaches one primary image per seeded product. The referenced SVG files
    /// ship with the project under wwwroot/uploads/products so no image path is
    /// broken on a fresh installation.
    /// </summary>
    private static async Task SeedProductImagesAsync(
        ApplicationDbContext context,
        Dictionary<string, Product> products)
    {
        if (await context.ProductImages.AnyAsync())
        {
            return;
        }

        var imageMap = new Dictionary<string, string>
        {
            ["Royal Chesterfield Sofa"] = "/uploads/products/sofa-1.svg",
            ["Modern Walnut Dining Table"] = "/uploads/products/table-1.svg",
            ["Velvet King Size Bed"] = "/uploads/products/bed-1.svg",
            ["Executive Office Desk"] = "/uploads/products/desk-1.svg",
            ["Marble Coffee Table"] = "/uploads/products/coffee-table-1.svg",
            ["Classic Bookshelf"] = "/uploads/products/bookshelf-1.svg",
            ["Designer Floor Lamp"] = "/uploads/products/lamp-1.svg",
            ["Luxury TV Unit"] = "/uploads/products/tv-unit-1.svg"
        };

        var images = new List<ProductImage>();
        foreach (var (productName, imageUrl) in imageMap)
        {
            if (products.TryGetValue(productName, out var product))
            {
                images.Add(new ProductImage
                {
                    ProductId = product.Id,
                    ImageUrl = imageUrl,
                    AltText = productName,
                    IsPrimary = true,
                    DisplayOrder = 0
                });
            }
        }

        if (images.Count > 0)
        {
            context.ProductImages.AddRange(images);
            await context.SaveChangesAsync();
        }
    }

    /// <summary>
    /// Creates one delivered demo order so the dashboard and reports have data
    /// to aggregate on a fresh installation.
    /// </summary>
    private static async Task SeedSampleOrderAsync(
        ApplicationDbContext context,
        ApplicationUser? customer,
        Dictionary<string, Product> products)
    {
        if (customer == null || await context.Orders.AnyAsync())
        {
            return;
        }

        var orderedNames = new[]
        {
            "Royal Chesterfield Sofa",
            "Modern Walnut Dining Table",
            "Marble Coffee Table"
        };

        var orderedProducts = orderedNames
            .Where(products.ContainsKey)
            .Select(name => products[name])
            .ToList();

        if (orderedProducts.Count == 0)
        {
            return;
        }

        var items = orderedProducts.Select(product =>
        {
            var unitPrice = product.DiscountPrice ?? product.Price;
            return new OrderItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                Quantity = 1,
                UnitPrice = unitPrice,
                Subtotal = unitPrice
            };
        }).ToList();

        var subtotal = items.Sum(i => i.Subtotal);

        var order = new Order
        {
            UserId = customer.Id,
            OrderNumber = $"DM{DateTime.UtcNow:yyyyMMdd}0001",
            FullName = $"{customer.FirstName} {customer.LastName}",
            Phone = customer.Phone ?? "0511111111",
            City = customer.City ?? "Jeddah",
            Address = customer.Address ?? "Palestine Street, Jeddah",
            Subtotal = subtotal,
            ShippingCost = 0,
            Total = subtotal,
            Status = OrderStatus.Delivered,
            OrderDate = DateTime.UtcNow.AddDays(-15),
            UpdatedAt = DateTime.UtcNow.AddDays(-10),
            OrderItems = items
        };

        context.Orders.Add(order);
        await context.SaveChangesAsync();
    }

    /// <summary>Creates a few demo reviews for the seeded products.</summary>
    private static async Task SeedSampleReviewsAsync(
        ApplicationDbContext context,
        ApplicationUser? customer,
        Dictionary<string, Product> products)
    {
        if (customer == null || await context.Reviews.AnyAsync())
        {
            return;
        }

        var reviewSeeds = new List<(string ProductName, int Rating, string Comment, int DaysAgo)>
        {
            ("Royal Chesterfield Sofa", 5, "Absolutely stunning sofa! The leather quality is exceptional.", 10),
            ("Modern Walnut Dining Table", 4, "Beautiful dining table. The walnut finish is gorgeous.", 5),
            ("Marble Coffee Table", 5, "The marble top is breathtaking. Perfect for our living room.", 2)
        };

        var reviews = new List<Review>();
        foreach (var (productName, rating, comment, daysAgo) in reviewSeeds)
        {
            if (products.TryGetValue(productName, out var product))
            {
                reviews.Add(new Review
                {
                    ProductId = product.Id,
                    UserId = customer.Id,
                    Rating = rating,
                    Comment = comment,
                    CreatedAt = DateTime.UtcNow.AddDays(-daysAgo),
                    UpdatedAt = DateTime.UtcNow.AddDays(-daysAgo)
                });
            }
        }

        if (reviews.Count > 0)
        {
            context.Reviews.AddRange(reviews);
            await context.SaveChangesAsync();
        }
    }
}