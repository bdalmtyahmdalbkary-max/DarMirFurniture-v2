namespace DarMirFurniture.Services;

/// <summary>
/// Stores uploaded images on disk under wwwroot/uploads/{folder} using GUID
/// file names, and removes physical files when images are replaced or deleted
/// so no orphaned files are left on the server.
/// </summary>
public class ImageService : IImageService
{
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<ImageService> _logger;

    private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

    private static readonly string[] AllowedContentTypes =
    {
        "image/jpeg", "image/pjpeg", "image/png", "image/webp"
    };

    private const long MaxFileSize = 5 * 1024 * 1024; // 5 MB
    private const string UploadsRoot = "uploads";

    public ImageService(IWebHostEnvironment environment, ILogger<ImageService> logger)
    {
        _environment = environment;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<string> UploadImageAsync(IFormFile file, string folder = "products")
    {
        var validationError = GetValidationError(file);
        if (validationError != null)
        {
            throw new InvalidOperationException(validationError);
        }

        var safeFolder = SanitizeFolderName(folder);
        var webRoot = GetWebRootPath();
        var uploadsFolder = Path.Combine(webRoot, UploadsRoot, safeFolder);
        Directory.CreateDirectory(uploadsFolder);

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var filePath = Path.Combine(uploadsFolder, fileName);

        await using (var stream = new FileStream(filePath, FileMode.Create))
        {
            await file.CopyToAsync(stream);
        }

        return $"/{UploadsRoot}/{safeFolder}/{fileName}";
    }

    /// <inheritdoc />
    public async Task<string> ReplaceImageAsync(IFormFile file, string? existingImageUrl, string folder = "products")
    {
        // Upload first: if the upload fails the old image is still intact.
        var newUrl = await UploadImageAsync(file, folder);
        await DeleteImageAsync(existingImageUrl);
        return newUrl;
    }

    /// <inheritdoc />
    public Task DeleteImageAsync(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
        {
            return Task.CompletedTask;
        }

        try
        {
            var webRoot = GetWebRootPath();
            var relativePath = imageUrl.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar);
            var fullPath = Path.GetFullPath(Path.Combine(webRoot, relativePath));

            // Guard against path traversal: only delete inside wwwroot/uploads.
            var uploadsRootPath = Path.GetFullPath(Path.Combine(webRoot, UploadsRoot));
            if (!fullPath.StartsWith(uploadsRootPath, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Refused to delete image outside the uploads folder: {ImageUrl}", imageUrl);
                return Task.CompletedTask;
            }

            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }
        catch (Exception ex)
        {
            // A missing or locked file must never break the business operation.
            _logger.LogWarning(ex, "Could not delete the image file {ImageUrl}.", imageUrl);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public bool IsValidImage(IFormFile? file) => GetValidationError(file) == null;

    /// <inheritdoc />
    public string? GetValidationError(IFormFile? file)
    {
        if (file == null || file.Length == 0)
        {
            return "لم يتم اختيار صورة صالحة.";
        }

        if (file.Length > MaxFileSize)
        {
            return "حجم الصورة يجب أن لا يتجاوز 5 ميجابايت.";
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (string.IsNullOrEmpty(extension) || !AllowedExtensions.Contains(extension))
        {
            return "صيغة الصورة غير مدعومة. الصيغ المسموحة: JPG, JPEG, PNG, WebP.";
        }

        var contentType = file.ContentType?.ToLowerInvariant() ?? string.Empty;
        if (!AllowedContentTypes.Contains(contentType))
        {
            return "نوع محتوى الملف غير مطابق لصورة مدعومة.";
        }

        return null;
    }

    /// <summary>
    /// Resolves the physical wwwroot path, creating it if the folder is missing
    /// (WebRootPath is null when wwwroot does not exist on a fresh checkout).
    /// </summary>
    private string GetWebRootPath()
    {
        var webRoot = _environment.WebRootPath;
        if (string.IsNullOrEmpty(webRoot))
        {
            webRoot = Path.Combine(_environment.ContentRootPath, "wwwroot");
        }

        Directory.CreateDirectory(webRoot);
        return webRoot;
    }

    /// <summary>
    /// Keeps the caller supplied folder name to a simple, safe segment.
    /// </summary>
    private static string SanitizeFolderName(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            return "products";
        }

        var cleaned = new string(folder.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        return string.IsNullOrEmpty(cleaned) ? "products" : cleaned;
    }
}