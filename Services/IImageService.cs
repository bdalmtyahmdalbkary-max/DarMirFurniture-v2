namespace DarMirFurniture.Services;

/// <summary>
/// Handles the physical storage of uploaded images under wwwroot/uploads.
/// </summary>
public interface IImageService
{
    /// <summary>
    /// Validates and stores an uploaded image, returning the web-relative URL
    /// (for example "/uploads/products/&lt;guid&gt;.jpg").
    /// </summary>
    Task<string> UploadImageAsync(IFormFile file, string folder = "products");

    /// <summary>
    /// Replaces an existing image: uploads the new file and deletes the old one.
    /// Returns the URL of the newly stored image.
    /// </summary>
    Task<string> ReplaceImageAsync(IFormFile file, string? existingImageUrl, string folder = "products");

    /// <summary>
    /// Deletes the physical file behind a stored image URL. Safe to call with
    /// a null/empty value or with a URL whose file no longer exists.
    /// </summary>
    Task DeleteImageAsync(string? imageUrl);

    /// <summary>
    /// Returns true when the uploaded file is a supported, non-empty image
    /// that does not exceed the maximum allowed size.
    /// </summary>
    bool IsValidImage(IFormFile? file);

    /// <summary>
    /// Returns a human readable reason why the file was rejected, or null when
    /// the file is valid. Used to surface validation messages in the UI.
    /// </summary>
    string? GetValidationError(IFormFile? file);
}