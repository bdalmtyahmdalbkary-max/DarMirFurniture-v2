using DarMirFurniture.Models;
using DarMirFurniture.ViewModels;

namespace DarMirFurniture.Services;

/// <summary>
/// Result of a delete attempt: business rules can block the operation
/// (for example a product that already appears in customer orders).
/// </summary>
public record OperationResult(bool Success, string Message)
{
    public static OperationResult Ok(string message) => new(true, message);
    public static OperationResult Fail(string message) => new(false, message);
}

public interface IProductService
{
    Task<ProductFilterViewModel> GetFilteredProductsAsync(ProductFilterViewModel filter);
    Task<ProductDetailViewModel?> GetProductDetailAsync(int id, string? userId = null);
    Task<Product?> GetProductByIdAsync(int id);
    Task<List<Product>> GetAllProductsAsync();
    Task<List<ProductListItemViewModel>> GetFeaturedProductsAsync(int count = 8);
    Task<List<ProductListItemViewModel>> GetNewProductsAsync(int count = 8);
    Task<List<ProductListItemViewModel>> GetDiscountedProductsAsync(int count = 8);
    Task CreateProductAsync(ProductViewModel model);
    Task UpdateProductAsync(ProductViewModel model);

    /// <summary>
    /// Deletes a product together with its physical image files. The product is
    /// kept when it is already referenced by customer orders, because order
    /// history must stay intact.
    /// </summary>
    Task<OperationResult> DeleteProductAsync(int id);

    /// <summary>
    /// Deletes a single product image (database row + physical file) and keeps
    /// a primary image assigned when possible.
    /// </summary>
    Task<OperationResult> DeleteProductImageAsync(int productId, int imageId);

    Task<int> GetTotalCountAsync();
}