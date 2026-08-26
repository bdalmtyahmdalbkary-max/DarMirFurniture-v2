using DarMirFurniture.Models;
using DarMirFurniture.ViewModels;

namespace DarMirFurniture.Services;

public interface IReviewService
{
    Task<List<ReviewViewModel>> GetProductReviewsAsync(int productId, string? currentUserId = null);
    Task<List<Review>> GetAllReviewsAsync();

    /// <summary>
    /// Creates a review for the given product. A customer may review the same
    /// product only once, therefore the attempt fails when a review already
    /// exists instead of creating a duplicate row.
    /// </summary>
    Task<OperationResult> CreateReviewAsync(string userId, CreateReviewViewModel model);

    Task<OperationResult> UpdateReviewAsync(int reviewId, string userId, CreateReviewViewModel model);

    /// <summary>
    /// Returns true when the customer already reviewed the given product.
    /// </summary>
    Task<bool> HasUserReviewedAsync(int productId, string userId);

    /// <summary>
    /// Deletes a review. Pass the owner id to enforce ownership, or null to
    /// delete as an administrator (moderation).
    /// </summary>
    Task DeleteReviewAsync(int reviewId, string? userId);

    Task<Review?> GetByIdAsync(int id);
}