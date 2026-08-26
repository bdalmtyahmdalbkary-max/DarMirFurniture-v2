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
/// Every Identity operation is verified and every optional dependency is null
/// checked, so a failing role or user creation is logged and skipped instead of
/// crashing the application start-up with a NullReferenceException.
/// </summary>
public static class SeedData
{
    private const string AdminEmail = "admin@darmir.com";
    private const string AdminPassword = "Admin@123";
    private const string CustomerEmail = "customer@darmir.com";
    private const string CustomerPassword = "Customer@123";

    public static async Task InitializeAsync(IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);

        var logger = serviceProvider.GetService<ILoggerFactory>()?.CreateLogger("DarMirFurniture.Seed");

        // Resolving the required services explicitly keeps the failure message
        // readable when the DI container is not configured as expected.
        var context = serviceProvider.GetService<ApplicationDbContext>();
        var userManager = serviceProvider.GetService<UserManager<ApplicationUser>>();
        var roleManager = serviceProvider.GetService<RoleManager<IdentityRole>>();

        if (context == null || userManager == null || roleManager == null)
        {
            logger?.LogError(
                "Seeding skipped: ApplicationDbContext, UserManager or RoleManager is not registered.");
            return;
        }

        // Program.cs already applied migrations; calling it here as well is
        // harmless and keeps the seeder usable in isolation (e.g. tests).
        await context.Database.MigrateAsync();

        await SeedRolesAsync(roleManager, logger);

        var admin = await SeedUserAsync(userManager, logger, new ApplicationUser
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

        var customer = await SeedUserAsync(userManager, logger, new ApplicationUser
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

        if (admin == null)
        {
            logger?.LogWarning("The administrator account could not be seeded. Check the password policy.");
        }

        var categories = await SeedCategoriesAsync(context);
        var brands = await SeedBrandsAsync(context);
        var products = await SeedProductsAsync(context, categories, brands);
        await SeedProductImagesAsync(context, products);
        var tags = await SeedTagsAsync(context);
        await SeedProductTagsAsync(context, products, tags);
        await SeedSampleOrderAsync(context, customer, products);
        await SeedSampleReviewsAsync(context, customer, products);
    }

    /// <summary>
    /// Creates the Admin and Customer roles when missing and logs the Identity
    /// errors instead of silently continuing with a half configured store.
    /// </summary>
    private static async Task SeedRolesAsync(RoleManager<IdentityRole> roleManager, ILogger? logger)
    {
        string[] roles = { "Admin", "Customer" };
        foreach (var role in roles)
        {
            try
            {
                if (await roleManager.RoleExistsAsync(role))
                {
                    continue;
                }

                var result = await roleManager.CreateAsync(new IdentityRole(role));
                if (!result.Succeeded)
                {
                    logger?.LogError(
                        "Could not create the role '{Role}': {Errors}",
                        role,
                        string.Join("; ", result.Errors.Select(e => e.Description)));
                }
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Unexpected error while creating the role '{Role}'.", role);
            }
        }
    }

    /// <summary>
    /// Creates a user with a properly hashed password when the e-mail is not
    /// registered yet, and guarantees the role assignment in both cases.
    /// Returns null when the account could not be created, so callers can skip
    /// the dependent demo data instead of dereferencing a null user.
    /// </summary>
    private static async Task<ApplicationUser?> SeedUserAsync(
        UserManager<ApplicationUser> userManager,
        ILogger? logger,
        ApplicationUser template,
        string password,
        string role)
    {
        if (string.IsNullOrWhiteSpace(template.Email))
        {
            logger?.LogError("Cannot seed a user without an e-mail address.");
            return null;
        }

        try
        {
            var existing = await userManager.FindByEmailAsync(template.Email);
            if (existing != null)
            {
                if (!await userManager.IsInRoleAsync(existing, role))
                {
                    var addResult = await userManager.AddToRoleAsync(existing, role);
                    if (!addResult.Succeeded)
                    {
                        logger?.LogError(
                            "Could not assign the role '{Role}' to '{Email}': {Errors}",
                            role,
                            template.Email,
                            string.Join("; ", addResult.Errors.Select(e => e.Description)));
                    }
                }

                return existing;
            }

            var result = await userManager.CreateAsync(template, password);
            if (!result.Succeeded)
            {
                logger?.LogError(
                    "Could not create the user '{Email}': {Errors}",
                    template.Email,
                    string.Join("; ", result.Errors.Select(e => e.Description)));
                return null;
            }

            var roleResult = await userManager.AddToRoleAsync(template, role);
            if (!roleResult.Succeeded)
            {
                logger?.LogError(
                    "The user '{Email}' was created but the role '{Role}' could not be assigned: {Errors}",
                    template.Email,
                    role,
                    string.Join("; ", roleResult.Errors.Select(e => e.Description)));
            }

            return template;
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Unexpected error while seeding the user '{Email}'.", template.Email);
            return null;
        }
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

    /// <summary>Seeds the reusable product tags and returns them by name.</summary>
    private static async Task<Dictionary<string, Tag>> SeedTagsAsync(ApplicationDbContext context)
    {
        if (!await context.Tags.AnyAsync())
        {
            var newTags = new List<Tag>
            {
                new() { Name = "Luxury", Description = "Premium high-end pieces", IsActive = true },
                new() { Name = "Modern", Description = "Contemporary designs", IsActive = true },
                new() { Name = "Classic", Description = "Timeless traditional designs", IsActive = true },
                new() { Name = "Handmade", Description = "Crafted by artisans", IsActive = true },
                new() { Name = "Best Seller", Description = "Most popular products", IsActive = true },
                new() { Name = "Wooden", Description = "Made mainly of wood", IsActive = true }
            };
            context.Tags.AddRange(newTags);
            await context.SaveChangesAsync();
        }

        return await context.Tags.ToDictionaryAsync(t => t.Name, t => t);
    }

    /// <summary>
    /// Fills the ProductTags junction table, demonstrating the Many-to-Many
    /// relationship between products and tags. Existing associations are kept.
    /// </summary>
    private static async Task SeedProductTagsAsync(
        ApplicationDbContext context,
        Dictionary<string, Product> products,
        Dictionary<string, Tag> tags)
    {
        if (products.Count == 0 || tags.Count == 0 || await context.ProductTags.AnyAsync())
        {
            return;
        }

        var associations = new Dictionary<string, string[]>
        {
            ["Royal Chesterfield Sofa"] = new[] { "Luxury", "Classic", "Best Seller" },
            ["Modern Walnut Dining Table"] = new[] { "Modern", "Wooden", "Handmade" },
            ["Velvet King Size Bed"] = new[] { "Luxury", "Classic" },
            ["Executive Office Desk"] = new[] { "Modern", "Wooden" },
            ["Marble Coffee Table"] = new[] { "Luxury", "Modern", "Best Seller" },
            ["Classic Bookshelf"] = new[] { "Classic", "Wooden", "Handmade" },
            ["Designer Floor Lamp"] = new[] { "Modern" },
            ["Luxury TV Unit"] = new[] { "Luxury", "Wooden" }
        };

        var productTags = new List<ProductTag>();
        foreach (var (productName, tagNames) in associations)
        {
            if (!products.TryGetValue(productName, out var product))
            {
                continue;
            }

            foreach (var tagName in tagNames.Distinct())
            {
                if (tags.TryGetValue(tagName, out var tag))
                {
                    productTags.Add(new ProductTag
                    {
                        ProductId = product.Id,
                        TagId = tag.Id,
                        AssignedAt = DateTime.UtcNow
                    });
                }
            }
        }

        if (productTags.Count > 0)
        {
            context.ProductTags.AddRange(productTags);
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

        // The order number must stay unique, so an existing value is skipped.
        var orderNumber = $"DM{DateTime.UtcNow:yyMMdd}000001";
        if (await context.Orders.AnyAsync(o => o.OrderNumber == orderNumber))
        {
            return;
        }

        var order = new Order
        {
            UserId = customer.Id,
            OrderNumber = orderNumber,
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

    /// <summary>
    /// Creates a few demo reviews for the seeded products. Only one review per
    /// (product, customer) pair is created so the uniqueness rule holds.
    /// </summary>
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
        var seenProductIds = new HashSet<int>();

        foreach (var (productName, rating, comment, daysAgo) in reviewSeeds)
        {
            if (!products.TryGetValue(productName, out var product))
            {
                continue;
            }

            // The same customer must not review the same product twice.
            if (!seenProductIds.Add(product.Id))
            {
                continue;
            }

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

        if (reviews.Count > 0)
        {
            context.Reviews.AddRange(reviews);
            await context.SaveChangesAsync();
        }
    }
}