using DarMirFurniture.Models;
using DarMirFurniture.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DarMirFurniture.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin")]
public class CategoriesController : Controller
{
    private readonly ICategoryService _categoryService;
    private readonly IImageService _imageService;

    public CategoriesController(ICategoryService categoryService, IImageService imageService)
    {
        _categoryService = categoryService;
        _imageService = imageService;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.Title = "Manage Categories";
        ViewData["PageTitle"] = "Categories";
        var categories = await _categoryService.GetAllAsync();
        return View(categories);
    }

    public IActionResult Create()
    {
        ViewBag.Title = "Create Category";
        ViewData["PageTitle"] = "Create Category";
        return View(new Category { IsActive = true });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Category category, IFormFile? image)
    {
        ValidateImage(image);

        if (!ModelState.IsValid)
        {
            ViewBag.Title = "Create Category";
            ViewData["PageTitle"] = "Create Category";
            return View(category);
        }

        if (image != null && image.Length > 0)
        {
            category.ImageUrl = await _imageService.UploadImageAsync(image, "categories");
        }

        await _categoryService.CreateAsync(category);
        TempData["Success"] = "تم إنشاء الفئة بنجاح";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var category = await _categoryService.GetByIdAsync(id);
        if (category == null) return NotFound();

        ViewBag.Title = "Edit Category";
        ViewData["PageTitle"] = "Edit Category";
        return View(category);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Category category, IFormFile? image)
    {
        ValidateImage(image);

        if (!ModelState.IsValid)
        {
            ViewBag.Title = "Edit Category";
            ViewData["PageTitle"] = "Edit Category";
            return View(category);
        }

        // Keep the stored image when the admin does not upload a new one.
        var existing = await _categoryService.GetByIdAsync(category.Id);
        if (existing == null) return NotFound();

        category.CreatedAt = existing.CreatedAt;
        category.ImageUrl = existing.ImageUrl;

        if (image != null && image.Length > 0)
        {
            category.ImageUrl = await _imageService.ReplaceImageAsync(image, existing.ImageUrl, "categories");
        }

        await _categoryService.UpdateAsync(category);
        TempData["Success"] = "تم تحديث الفئة بنجاح";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var category = await _categoryService.GetByIdAsync(id);
        if (category == null)
        {
            TempData["Error"] = "الفئة غير موجودة.";
            return RedirectToAction(nameof(Index));
        }

        // Remove the physical image so no orphaned file remains on disk.
        await _imageService.DeleteImageAsync(category.ImageUrl);
        await _categoryService.DeleteAsync(id);

        TempData["Success"] = "تم حذف الفئة بنجاح. المنتجات المرتبطة أصبحت بدون فئة.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Surfaces upload problems instead of silently ignoring the file.</summary>
    private void ValidateImage(IFormFile? image)
    {
        if (image == null || image.Length == 0) return;

        var error = _imageService.GetValidationError(image);
        if (error != null)
        {
            ModelState.AddModelError("image", error);
        }
    }
}