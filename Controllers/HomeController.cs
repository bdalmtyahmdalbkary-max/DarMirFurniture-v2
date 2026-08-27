using DarMirFurniture.Services;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace DarMirFurniture.Controllers;

public class HomeController : Controller
{
    private readonly IProductService _productService;
    private readonly ICategoryService _categoryService;

    public HomeController(IProductService productService, ICategoryService categoryService)
    {
        _productService = productService;
        _categoryService = categoryService;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.Title = "DarMir - Luxury Furniture & Home Decor";
        ViewData["FeaturedProducts"] = await _productService.GetFeaturedProductsAsync(8);
        ViewData["NewProducts"] = await _productService.GetNewProductsAsync(4);
        ViewData["DiscountedProducts"] = await _productService.GetDiscountedProductsAsync(4);
        ViewData["Categories"] = await _categoryService.GetActiveAsync();
        return View();
    }

    public IActionResult About()
    {
        ViewBag.Title = "About DarMir";
        return View();
    }

    public IActionResult Contact()
    {
        ViewBag.Title = "Contact Us";
        return View();
    }

    /// <summary>
    /// Single error endpoint used by both <c>UseExceptionHandler</c> and
    /// <c>UseStatusCodePagesWithReExecute</c>. It reports the real HTTP status
    /// code and the address that failed, so a missing route (404) is no longer
    /// indistinguishable from a server fault (500).
    /// </summary>
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error(int? statusCode = null)
    {
        var code = statusCode ?? HttpContext.Response.StatusCode;
        if (code < 400) code = 500;

        // Populated by UseStatusCodePagesWithReExecute for 404 / 403 responses.
        var reExecute = HttpContext.Features.Get<IStatusCodeReExecuteFeature>();
        var originalPath = reExecute is null
            ? null
            : $"{reExecute.OriginalPathBase}{reExecute.OriginalPath}{reExecute.OriginalQueryString}";

        ViewBag.StatusCode = code;
        ViewBag.OriginalPath = originalPath;
        ViewBag.Title = code == 404 ? "Page not found" : "Something went wrong";

        Response.StatusCode = code;
        return View();
    }
}