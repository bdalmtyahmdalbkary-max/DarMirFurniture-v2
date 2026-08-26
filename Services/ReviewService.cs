using DarMirFurniture.Data;
using DarMirFurniture.Models;
using DarMirFurniture.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace DarMirFurniture.Services;

public class ReviewService : IReviewService
{
    private readonly ApplicationDbContext _context;

    public ReviewService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<ReviewViewModel>> GetProductReviewsAsync(int productId, string? currentUserId = null)
    {
        return await _context.Reviews
            .Where(r => r.ProductId == productId)
            .Include(r => r.User)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new ReviewViewModel
            {
                Id = r.Id,
                ProductId = r.ProductId,
                UserId = r.UserId,
                UserName = r.User.FirstName + " " + r.User.LastName,
                Rating = r.Rating,
                Comment = r.Comment,
                CreatedAt = r.CreatedAt,
                IsOwner = r.UserId == currentUserId
            })
            .ToListAsync();
    }

    public async Task<List<Review>> GetAllReviewsAsync()
    {
        return await _context.Reviews
            .Include(r => r.Product)
            .Include(r => r.User)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<bool> HasUserReviewedAsync(int productId, string userId)
    {
        if (string.IsNullOrEmpty(userId)) return false;

        return await _context.Reviews
            .AnyAsync(r => r.ProductId == productId && r.UserId == userId);
    }

    /// <inheritdoc />
    public async Task<OperationResult> CreateReviewAsync(string userId, CreateReviewViewModel model)
    {
        if (string.IsNullOrEmpty(userId))
        {
            return OperationResult.Fail("يجب تسجيل الدخول لإضافة مراجعة.");
        }

        var productExists = await _context.Products.AnyAsync(p => p.Id == model.ProductId);
        if (!productExists)
        {
            return OperationResult.Fail("المنتج غير موجود.");
        }

        // Business rule: one review per customer per product.
        var existing = await _context.Reviews
            .FirstOrDefaultAsync(r => r.ProductId == model.ProductId && r.UserId == userId);

        if (existing != null)
        {
            return OperationResult.Fail("لقد قمت بمراجعة هذا المنتج مسبقاً. يمكنك تعديل مراجعتك الحالية.");
        }

        var review = new Review
        {
            ProductId = model.ProductId,
            UserId = userId,
            Rating = model.Rating,
            Comment = model.Comment,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _context.Reviews.Add(review);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Two concurrent requests can pass the check above; the unique
            // index (ProductId, UserId) is the final guarantee.
            _context.Entry(review).State = EntityState.Detached;
            return OperationResult.Fail("لقد قمت بمراجعة هذا المنتج مسبقاً.");
        }

        return OperationResult.Ok("تم إضافة المراجعة بنجاح.");
    }

    /// <inheritdoc />
    public async Task<OperationResult> UpdateReviewAsync(int reviewId, string userId, CreateReviewViewModel model)
    {
        var review = await _context.Reviews.FirstOrDefaultAsync(r => r.Id == reviewId && r.UserId == userId);
        if (review == null)
        {
            return OperationResult.Fail("المراجعة غير موجودة أو لا تملك صلاحية تعديلها.");
        }

        review.Rating = model.Rating;
        review.Comment = model.Comment;
        review.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return OperationResult.Ok("تم تحديث المراجعة بنجاح.");
    }

    /// <inheritdoc />
    public async Task DeleteReviewAsync(int reviewId, string? userId)
    {
        // A null userId means the caller is an administrator moderating content.
        var review = string.IsNullOrEmpty(userId)
            ? await _context.Reviews.FindAsync(reviewId)
            : await _context.Reviews.FirstOrDefaultAsync(r => r.Id == reviewId && r.UserId == userId);

        if (review != null)
        {
            _context.Reviews.Remove(review);
            await _context.SaveChangesAsync();
        }
    }

    public async Task<Review?> GetByIdAsync(int id)
    {
        return await _context.Reviews.Include(r => r.User).Include(r => r.Product).FirstOrDefaultAsync(r => r.Id == id);
    }
}