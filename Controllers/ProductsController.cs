using DarMirFurniture.Models;
using DarMirFurniture.Services;
using DarMirFurniture.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace DarMirFurniture.Controllers;

public class ProductsController : Controller
{
    private readonly IProductService _productService;
    private readonly IReviewService _reviewService;
    private readonly UserManager<ApplicationUser> _userManager;

    public ProductsController(
        IProductService productService,
        IReviewService reviewService,
        UserManager<ApplicationUser> userManager)
    {
        _productService = productService;
        _reviewService = reviewService;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(ProductFilterViewModel filter)
    {
        ViewBag.Title = "Our Products";
        var result = await _productService.GetFilteredProductsAsync(filter);
        return View(result);
    }

    public async Task<IActionResult> Details(int id)
    {
        var userId = _userManager.GetUserId(User);
        var product = await _productService.GetProductDetailAsync(id, userId);
        if (product == null) return NotFound();

        // Hide the "write a review" form when the customer already reviewed
        // this product, because only one review per customer is allowed.
        product.HasReviewed = !string.IsNullOrEmpty(userId)
            && await _reviewService.HasUserReviewedAsync(id, userId);

        ViewBag.Title = product.Name;
        ViewData["ProductName"] = product.Name;
        return View(product);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddReview(CreateReviewViewModel model)
    {
        if (!ModelState.IsValid)
        {
            // Show the real reason instead of a silent redirect.
            var firstError = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault();

            TempData["Error"] = firstError ?? "يرجى اختيار تقييم وكتابة تعليق.";
            return RedirectToAction(nameof(Details), new { id = model.ProductId });
        }

        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var result = await _reviewService.CreateReviewAsync(userId, model);
        if (result.Success)
        {
            TempData["Success"] = result.Message;
        }
        else
        {
            TempData["Error"] = result.Message;
        }

        return RedirectToAction(nameof(Details), new { id = model.ProductId });
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteReview(int reviewId, int productId)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        // Admins may moderate any review; customers only their own.
        var isAdmin = User.IsInRole("Admin");
        await _reviewService.DeleteReviewAsync(reviewId, isAdmin ? null : userId);

        TempData["Success"] = "تم حذف المراجعة";
        return RedirectToAction(nameof(Details), new { id = productId });
    }
}