using DarMirFurniture.Services;
using DarMirFurniture.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace DarMirFurniture.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "Admin")]
public class ProductsController : Controller
{
    private readonly IProductService _productService;
    private readonly ICategoryService _categoryService;
    private readonly IBrandService _brandService;
    private readonly IImageService _imageService;
    private readonly ITagService _tagService;

    public ProductsController(
        IProductService productService,
        ICategoryService categoryService,
        IBrandService brandService,
        IImageService imageService,
        ITagService tagService)
    {
        _productService = productService;
        _categoryService = categoryService;
        _brandService = brandService;
        _imageService = imageService;
        _tagService = tagService;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.Title = "Manage Products";
        ViewData["PageTitle"] = "Products";
        var products = await _productService.GetAllProductsAsync();
        return View(products);
    }

    public async Task<IActionResult> Create()
    {
        ViewBag.Title = "Create Product";
        ViewData["PageTitle"] = "Create Product";
        await LoadDropdowns();
        return View(new ProductViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductViewModel model)
    {
        ValidateUploadedImages(model);

        if (!ModelState.IsValid)
        {
            ViewBag.Title = "Create Product";
            ViewData["PageTitle"] = "Create Product";
            await LoadDropdowns();
            return View(model);
        }

        await _productService.CreateProductAsync(model);
        TempData["Success"] = "تم إنشاء المنتج بنجاح";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var product = await _productService.GetProductByIdAsync(id);
        if (product == null) return NotFound();

        ViewBag.Title = "Edit Product";
        ViewData["PageTitle"] = "Edit Product";
        await LoadDropdowns();

        var model = new ProductViewModel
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
            CategoryId = product.CategoryId,
            BrandId = product.BrandId,
            StockQuantity = product.StockQuantity,
            ReorderLevel = product.ReorderLevel,
            IsAvailable = product.IsAvailable,
            IsFeatured = product.IsFeatured,
            IsNew = product.IsNew
        };

        // Pre-select the tags currently stored in the ProductTags table.
        model.SelectedTagIds = await _tagService.GetTagIdsForProductAsync(product.Id);

        ViewData["ExistingImages"] = product.ProductImages
            .OrderByDescending(i => i.IsPrimary)
            .ThenBy(i => i.DisplayOrder)
            .ToList();

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ProductViewModel model)
    {
        ValidateUploadedImages(model);

        if (!ModelState.IsValid)
        {
            ViewBag.Title = "Edit Product";
            ViewData["PageTitle"] = "Edit Product";
            await LoadDropdowns();

            var current = await _productService.GetProductByIdAsync(model.Id);
            ViewData["ExistingImages"] = current?.ProductImages
                .OrderByDescending(i => i.IsPrimary)
                .ThenBy(i => i.DisplayOrder)
                .ToList() ?? new();

            return View(model);
        }

        await _productService.UpdateProductAsync(model);
        TempData["Success"] = "تم تحديث المنتج بنجاح";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _productService.DeleteProductAsync(id);

        if (result.Success)
        {
            TempData["Success"] = result.Message;
        }
        else
        {
            TempData["Error"] = result.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteImage(int imageId, int productId)
    {
        var result = await _productService.DeleteProductImageAsync(productId, imageId);

        if (result.Success)
        {
            TempData["Success"] = result.Message;
        }
        else
        {
            TempData["Error"] = result.Message;
        }

        return RedirectToAction(nameof(Edit), new { id = productId });
    }

    /// <summary>
    /// Adds a model error for every rejected upload so the admin sees exactly
    /// which file failed instead of silently losing it.
    /// </summary>
    private void ValidateUploadedImages(ProductViewModel model)
    {
        if (model.Images == null) return;

        foreach (var file in model.Images)
        {
            if (file == null || file.Length == 0) continue;

            var error = _imageService.GetValidationError(file);
            if (error != null)
            {
                ModelState.AddModelError(nameof(model.Images), $"{file.FileName}: {error}");
            }
        }
    }

    private async Task LoadDropdowns()
    {
        ViewBag.Categories = new SelectList(await _categoryService.GetActiveAsync(), "Id", "Name");
        ViewBag.Brands = new SelectList(await _brandService.GetActiveAsync(), "Id", "Name");

        // Available tags for the Many-to-Many assignment checkboxes.
        ViewData["AvailableTags"] = await _tagService.GetActiveAsync();
    }
}