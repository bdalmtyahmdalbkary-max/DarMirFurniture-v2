using DarMirFurniture.Models;
using DarMirFurniture.ViewModels;

namespace DarMirFurniture.Services;

public interface IReviewService
{
    Task<List<ReviewViewModel>> GetProductReviewsAsync(int productId, string? currentUserId = null);
    Task<List<Review>> GetAllReviewsAsync();
    Task CreateReviewAsync(string userId, CreateReviewViewModel model);
    Task UpdateReviewAsync(int reviewId, string userId, CreateReviewViewModel model);

    /// <summary>
    /// Deletes a review. Pass the owner id to enforce ownership, or null to
    /// delete as an administrator (moderation).
    /// </summary>
    Task DeleteReviewAsync(int reviewId, string? userId);

    Task<Review?> GetByIdAsync(int id);
}