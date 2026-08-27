using DarMirFurniture.Models;
using DarMirFurniture.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DarMirFurniture.Areas.Admin.Controllers;

/// <summary>
/// Full CRUD for the product tags. Tags are the Tag side of the Many-to-Many
/// relationship Product -&gt; ProductTag &lt;- Tag, therefore managing them here
/// also drives the storefront tag filter and the product tag assignment.
/// </summary>
[Area("Admin")]
[Authorize(Roles = "Admin")]
public class TagsController : Controller
{
    private readonly ITagService _tagService;

    public TagsController(ITagService tagService)
    {
        _tagService = tagService;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.Title = "Manage Tags";
        ViewData["PageTitle"] = "Tags";

        var tags = await _tagService.GetAllWithUsageAsync();
        return View(tags);
    }

    public IActionResult Create()
    {
        ViewBag.Title = "Create Tag";
        ViewData["PageTitle"] = "Create Tag";
        return View(new Tag { IsActive = true });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Tag tag)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Title = "Create Tag";
            ViewData["PageTitle"] = "Create Tag";
            return View(tag);
        }

        var result = await _tagService.CreateAsync(tag);
        if (!result.Success)
        {
            ModelState.AddModelError(nameof(Tag.Name), result.Message);
            ViewBag.Title = "Create Tag";
            ViewData["PageTitle"] = "Create Tag";
            return View(tag);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var tag = await _tagService.GetByIdAsync(id);
        if (tag == null) return NotFound();

        ViewBag.Title = "Edit Tag";
        ViewData["PageTitle"] = "Edit Tag";
        return View(tag);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Tag tag)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Title = "Edit Tag";
            ViewData["PageTitle"] = "Edit Tag";
            return View(tag);
        }

        var result = await _tagService.UpdateAsync(tag);
        if (!result.Success)
        {
            ModelState.AddModelError(nameof(Tag.Name), result.Message);
            ViewBag.Title = "Edit Tag";
            ViewData["PageTitle"] = "Edit Tag";
            return View(tag);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _tagService.DeleteAsync(id);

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
}