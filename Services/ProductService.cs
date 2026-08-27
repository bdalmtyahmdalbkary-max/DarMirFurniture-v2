using DarMirFurniture.Data;
using DarMirFurniture.Models;
using DarMirFurniture.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace DarMirFurniture.Services;

public class ProductService : IProductService
{
    private readonly ApplicationDbContext _context;
    private readonly IImageService _imageService;
    private readonly ITagService _tagService;

    public ProductService(
        ApplicationDbContext context,
        IImageService imageService,
        ITagService tagService)
    {
        _context = context;
        _imageService = imageService;
        _tagService = tagService;
    }

    public async Task<ProductFilterViewModel> GetFilteredProductsAsync(ProductFilterViewModel filter)
    {
        // Defensive paging values: a manipulated query string must not break the page.
        if (filter.Page < 1) filter.Page = 1;
        if (filter.PageSize < 1 || filter.PageSize > 60) filter.PageSize = 12;

        // No Include() here: the result is projected with Select() into a
        // ProductListItemViewModel, so eager loading whole related entities
        // would only transfer columns the list never renders.
        var query = _context.Products.AsQueryable();

        // Row-level filtering with Where()
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.ToLower();
            query = query.Where(p =>
                p.Name.ToLower().Contains(term) ||
                p.Description.ToLower().Contains(term) ||
                (p.Brand != null && p.Brand.Name.ToLower().Contains(term)) ||
                (p.Material != null && p.Material.ToLower().Contains(term)));
        }

        if (filter.CategoryId.HasValue)
            query = query.Where(p => p.CategoryId == filter.CategoryId.Value);

        if (filter.BrandId.HasValue)
            query = query.Where(p => p.BrandId == filter.BrandId.Value);

        if (filter.MinPrice.HasValue)
            query = query.Where(p => p.Price >= filter.MinPrice.Value);

        if (filter.MaxPrice.HasValue)
            query = query.Where(p => p.Price <= filter.MaxPrice.Value);

        if (filter.IsAvailable.HasValue)
            query = query.Where(p => p.IsAvailable == filter.IsAvailable.Value);

        if (filter.IsFeatured.HasValue)
            query = query.Where(p => p.IsFeatured == filter.IsFeatured.Value);

        if (filter.IsNew.HasValue)
            query = query.Where(p => p.IsNew == filter.IsNew.Value);

        // Row-level filtering across the Many-to-Many relationship: keep only
        // the products whose ProductTags contain the requested tag.
        if (filter.TagId.HasValue)
            query = query.Where(p => p.ProductTags.Any(pt => pt.TagId == filter.TagId.Value));

        // Sorting
        query = filter.SortBy switch
        {
            "price_asc" => query.OrderBy(p => p.DiscountPrice ?? p.Price),
            "price_desc" => query.OrderByDescending(p => p.DiscountPrice ?? p.Price),
            "name" => query.OrderBy(p => p.Name),
            "newest" => query.OrderByDescending(p => p.CreatedAt),
            "rating" => query.OrderByDescending(p => p.Reviews.Any() ? p.Reviews.Average(r => r.Rating) : 0),
            _ => query.OrderByDescending(p => p.CreatedAt)
        };

        filter.TotalCount = await query.CountAsync();

        // Clamp the requested page to the available range so an out-of-range
        // page never renders an empty grid with a wrong "showing 0" message.
        var totalPages = filter.PageSize > 0
            ? (int)Math.Ceiling(filter.TotalCount / (double)filter.PageSize)
            : 1;
        if (totalPages > 0 && filter.Page > totalPages)
        {
            filter.Page = totalPages;
        }

        // Column-level projection with Select()
        filter.Products = await query
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(p => new ProductListItemViewModel
            {
                Id = p.Id,
                Name = p.Name,
                Price = p.Price,
                DiscountPrice = p.DiscountPrice,
                PrimaryImageUrl = p.ProductImages.FirstOrDefault(i => i.IsPrimary) != null
                    ? p.ProductImages.First(i => i.IsPrimary).ImageUrl
                    : p.ProductImages.FirstOrDefault() != null ? p.ProductImages.First().ImageUrl : null,
                CategoryName = p.Category != null ? p.Category.Name : null,
                BrandName = p.Brand != null ? p.Brand.Name : null,
                IsFeatured = p.IsFeatured,
                IsNew = p.IsNew,
                IsAvailable = p.IsAvailable,
                AverageRating = p.Reviews.Any() ? p.Reviews.Average(r => r.Rating) : 0,
                ReviewCount = p.Reviews.Count,

                // Projected from the junction table in the same SQL statement,
                // so no extra query is issued per product (no N+1).
                TagNames = p.ProductTags
                    .OrderBy(pt => pt.Tag.Name)
                    .Select(pt => pt.Tag.Name)
                    .ToList()
            })
            .ToListAsync();

        // Load filter options
        filter.Categories = await _context.Categories.Where(c => c.IsActive).OrderBy(c => c.DisplayOrder).ToListAsync();
        filter.Brands = await _context.Brands.Where(b => b.IsActive).OrderBy(b => b.Name).ToListAsync();
        filter.Tags = await _tagService.GetActiveAsync();

        return filter;
    }

    public async Task<ProductDetailViewModel?> GetProductDetailAsync(int id, string? userId = null)
    {
        // Include() eagerly loads the related brand, category and images in one
        // round trip. ThenInclude() is required for the second level: each
        // review needs its author, and each product tag needs its tag row.
        var product = await _context.Products
            .Include(p => p.Brand)
            .Include(p => p.Category)
            .Include(p => p.ProductImages)
            .Include(p => p.Reviews).ThenInclude(r => r.User)
            .Include(p => p.ProductTags).ThenInclude(pt => pt.Tag)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (product == null) return null;

        return new ProductDetailViewModel
        {
            Id = product.Id,
            Name = product.Name,
            Description = product.Description,
            Price = product.Price,
            DiscountPrice = product.DiscountPrice,
            Width = product.Width,
            Height = product.Height,
            Depth = product.Depth,
            Weight = product.Weight,
            Material = product.Material,
            Color = product.Color,
            BrandName = product.Brand?.Name,
            CategoryName = product.Category?.Name,
            IsAvailable = product.IsAvailable,
            IsFeatured = product.IsFeatured,
            IsNew = product.IsNew,
            StockQuantity = product.StockQuantity,
            TagNames = product.ProductTags
                .Select(pt => pt.Tag.Name)
                .OrderBy(name => name)
                .ToList(),
            Images = product.ProductImages
                .OrderByDescending(i => i.IsPrimary)
                .ThenBy(i => i.DisplayOrder)
                .ToList(),
            Reviews = product.Reviews.OrderByDescending(r => r.CreatedAt).Select(r => new ReviewViewModel
            {
                Id = r.Id,
                ProductId = r.ProductId,
                UserId = r.UserId,
                UserName = $"{r.User.FirstName} {r.User.LastName}",
                Rating = r.Rating,
                Comment = r.Comment,
                CreatedAt = r.CreatedAt,
                IsOwner = r.UserId == userId
            }).ToList(),
            AverageRating = product.Reviews.Any() ? product.Reviews.Average(r => r.Rating) : 0,
            ReviewCount = product.Reviews.Count
        };
    }

    public async Task<Product?> GetProductByIdAsync(int id)
    {
        return await _context.Products
            .Include(p => p.ProductImages)
            .Include(p => p.Category)
            .Include(p => p.Brand)
            .FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task<List<Product>> GetAllProductsAsync()
    {
        return await _context.Products
            .Include(p => p.Brand)
            .Include(p => p.Category)
            .Include(p => p.ProductImages)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();
    }

    public async Task<List<ProductListItemViewModel>> GetFeaturedProductsAsync(int count = 8)
    {
        // Projected with Select(), therefore no Include() is needed.
        return await _context.Products
            .Where(p => p.IsFeatured && p.IsAvailable)
            .OrderByDescending(p => p.CreatedAt)
            .Take(count)
            .Select(p => new ProductListItemViewModel
            {
                Id = p.Id,
                Name = p.Name,
                Price = p.Price,
                DiscountPrice = p.DiscountPrice,
                PrimaryImageUrl = p.ProductImages.FirstOrDefault(i => i.IsPrimary) != null
                    ? p.ProductImages.First(i => i.IsPrimary).ImageUrl
                    : p.ProductImages.FirstOrDefault() != null ? p.ProductImages.First().ImageUrl : null,
                BrandName = p.Brand != null ? p.Brand.Name : null,
                IsFeatured = true,
                IsNew = p.IsNew,
                IsAvailable = true,
                AverageRating = p.Reviews.Any() ? p.Reviews.Average(r => r.Rating) : 0,
                ReviewCount = p.Reviews.Count
            })
            .ToListAsync();
    }

    public async Task<List<ProductListItemViewModel>> GetNewProductsAsync(int count = 8)
    {
        // Projected with Select(), therefore no Include() is needed.
        return await _context.Products
            .Where(p => p.IsNew && p.IsAvailable)
            .OrderByDescending(p => p.CreatedAt)
            .Take(count)
            .Select(p => new ProductListItemViewModel
            {
                Id = p.Id,
                Name = p.Name,
                Price = p.Price,
                DiscountPrice = p.DiscountPrice,
                PrimaryImageUrl = p.ProductImages.FirstOrDefault(i => i.IsPrimary) != null
                    ? p.ProductImages.First(i => i.IsPrimary).ImageUrl
                    : p.ProductImages.FirstOrDefault() != null ? p.ProductImages.First().ImageUrl : null,
                BrandName = p.Brand != null ? p.Brand.Name : null,
                IsFeatured = p.IsFeatured,
                IsNew = true,
                IsAvailable = true,
                AverageRating = p.Reviews.Any() ? p.Reviews.Average(r => r.Rating) : 0,
                ReviewCount = p.Reviews.Count
            })
            .ToListAsync();
    }

    public async Task<List<ProductListItemViewModel>> GetDiscountedProductsAsync(int count = 8)
    {
        // Projected with Select(), therefore no Include() is needed.
        return await _context.Products
            .Where(p => p.DiscountPrice.HasValue && p.DiscountPrice < p.Price && p.IsAvailable)
            .OrderByDescending(p => p.CreatedAt)
            .Take(count)
            .Select(p => new ProductListItemViewModel
            {
                Id = p.Id,
                Name = p.Name,
                Price = p.Price,
                DiscountPrice = p.DiscountPrice,
                PrimaryImageUrl = p.ProductImages.FirstOrDefault(i => i.IsPrimary) != null
                    ? p.ProductImages.First(i => i.IsPrimary).ImageUrl
                    : p.ProductImages.FirstOrDefault() != null ? p.ProductImages.First().ImageUrl : null,
                BrandName = p.Brand != null ? p.Brand.Name : null,
                IsFeatured = p.IsFeatured,
                IsNew = p.IsNew,
                IsAvailable = true,
                AverageRating = p.Reviews.Any() ? p.Reviews.Average(r => r.Rating) : 0,
                ReviewCount = p.Reviews.Count
            })
            .ToListAsync();
    }

    public async Task CreateProductAsync(ProductViewModel model)
    {
        var product = new Product
        {
            Name = model.Name,
            Description = model.Description,
            Price = model.Price,
            DiscountPrice = model.DiscountPrice,
            Width = model.Width,
            Height = model.Height,
            Depth = model.Depth,
            Weight = model.Weight,
            Material = model.Material,
            Color = model.Color,
            CategoryId = model.CategoryId,
            BrandId = model.BrandId,
            StockQuantity = model.StockQuantity,
            ReorderLevel = model.ReorderLevel,
            IsAvailable = model.IsAvailable,
            IsFeatured = model.IsFeatured,
            IsNew = model.IsNew,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _context.Products.Add(product);
        await _context.SaveChangesAsync();

        // Many-to-Many: write the selected tags into the ProductTags table.
        await _tagService.SetProductTagsAsync(product.Id, model.SelectedTagIds);

        // Upload images: the first valid file becomes the primary image.
        if (model.Images != null)
        {
            var isFirst = true;
            var order = 0;
            foreach (var image in model.Images)
            {
                if (!_imageService.IsValidImage(image)) continue;

                var imageUrl = await _imageService.UploadImageAsync(image);
                _context.ProductImages.Add(new ProductImage
                {
                    ProductId = product.Id,
                    ImageUrl = imageUrl,
                    AltText = product.Name,
                    IsPrimary = isFirst,
                    DisplayOrder = order++
                });
                isFirst = false;
            }

            await _context.SaveChangesAsync();
        }
    }

    public async Task UpdateProductAsync(ProductViewModel model)
    {
        var product = await _context.Products
            .Include(p => p.ProductImages)
            .FirstOrDefaultAsync(p => p.Id == model.Id);

        if (product == null) return;

        product.Name = model.Name;
        product.Description = model.Description;
        product.Price = model.Price;
        product.DiscountPrice = model.DiscountPrice;
        product.Width = model.Width;
        product.Height = model.Height;
        product.Depth = model.Depth;
        product.Weight = model.Weight;
        product.Material = model.Material;
        product.Color = model.Color;
        product.CategoryId = model.CategoryId;
        product.BrandId = model.BrandId;
        product.StockQuantity = model.StockQuantity;
        product.ReorderLevel = model.ReorderLevel;
        product.IsAvailable = model.IsAvailable;
        product.IsFeatured = model.IsFeatured;
        product.IsNew = model.IsNew;
        product.UpdatedAt = DateTime.UtcNow;

        // Append newly uploaded images.
        if (model.Images != null && model.Images.Any())
        {
            var hasPrimary = product.ProductImages.Any(i => i.IsPrimary);
            var nextOrder = product.ProductImages.Count == 0
                ? 0
                : product.ProductImages.Max(i => i.DisplayOrder) + 1;

            foreach (var image in model.Images)
            {
                if (!_imageService.IsValidImage(image)) continue;

                var imageUrl = await _imageService.UploadImageAsync(image);
                _context.ProductImages.Add(new ProductImage
                {
                    ProductId = product.Id,
                    ImageUrl = imageUrl,
                    AltText = product.Name,
                    IsPrimary = !hasPrimary,
                    DisplayOrder = nextOrder++
                });
                hasPrimary = true;
            }
        }

        await _context.SaveChangesAsync();

        // Synchronise the Many-to-Many tag assignments with the posted form.
        await _tagService.SetProductTagsAsync(product.Id, model.SelectedTagIds);
    }

    /// <inheritdoc />
    public async Task<OperationResult> DeleteProductAsync(int id)
    {
        var product = await _context.Products
            .Include(p => p.ProductImages)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (product == null)
        {
            return OperationResult.Fail("المنتج غير موجود.");
        }

        // Order history must never be destroyed, so a sold product cannot be
        // deleted. It can be marked as unavailable instead.
        var isOrdered = await _context.OrderItems.AnyAsync(oi => oi.ProductId == id);
        if (isOrdered)
        {
            return OperationResult.Fail(
                "لا يمكن حذف هذا المنتج لأنه مرتبط بطلبات سابقة. يمكنك تعطيل التوفر (Unavailable) بدلاً من الحذف.");
        }

        // Remove any references from active shopping carts first.
        var cartItems = await _context.CartItems.Where(ci => ci.ProductId == id).ToListAsync();
        if (cartItems.Count > 0)
        {
            _context.CartItems.RemoveRange(cartItems);
        }

        // Delete physical image files (rows cascade with the product).
        foreach (var image in product.ProductImages)
        {
            await _imageService.DeleteImageAsync(image.ImageUrl);
        }

        _context.Products.Remove(product);
        await _context.SaveChangesAsync();

        return OperationResult.Ok("تم حذف المنتج بنجاح.");
    }

    /// <inheritdoc />
    public async Task<OperationResult> DeleteProductImageAsync(int productId, int imageId)
    {
        var image = await _context.ProductImages
            .FirstOrDefaultAsync(i => i.Id == imageId && i.ProductId == productId);

        if (image == null)
        {
            return OperationResult.Fail("الصورة غير موجودة.");
        }

        var wasPrimary = image.IsPrimary;

        await _imageService.DeleteImageAsync(image.ImageUrl);
        _context.ProductImages.Remove(image);
        await _context.SaveChangesAsync();

        // Promote another image to primary so the product keeps a main photo.
        if (wasPrimary)
        {
            var replacement = await _context.ProductImages
                .Where(i => i.ProductId == productId)
                .OrderBy(i => i.DisplayOrder)
                .FirstOrDefaultAsync();

            if (replacement != null)
            {
                replacement.IsPrimary = true;
                await _context.SaveChangesAsync();
            }
        }

        return OperationResult.Ok("تم حذف الصورة بنجاح.");
    }

    public async Task<int> GetTotalCountAsync()
    {
        return await _context.Products.CountAsync();
    }
}