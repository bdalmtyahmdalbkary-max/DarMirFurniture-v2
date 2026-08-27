using Microsoft.AspNetCore.Mvc;

namespace DarMirFurniture.Areas.Admin.Controllers;

/// <summary>
/// Bridge controller for the Admin area.
///
/// Identity and the shared layouts only expose the account pages in the root
/// area (<c>/Account/...</c>). When a link is generated while the ambient route
/// already contains <c>area = Admin</c> — or when the browser autocompletes an
/// address such as <c>/Admin/Account/Login</c> — MVC looks for an
/// <c>Account</c> controller inside the Admin area. Without this class no
/// controller matches, the request ends as a 404 and
/// <c>UseStatusCodePagesWithReExecute("/Home/Error")</c> renders the generic
/// "Oops! Something went wrong" page.
///
/// Every action below simply forwards to the real account action in the root
/// area, so the admin-prefixed URLs keep working instead of failing.
/// </summary>
[Area("Admin")]
public class AccountController : Controller
{
    /// <summary>/Admin/Account/Login → /Account/Login</summary>
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
        => RedirectToAction("Login", "Account", new { area = "", returnUrl });

    /// <summary>/Admin/Account/Register → /Account/Register</summary>
    [HttpGet]
    public IActionResult Register()
        => RedirectToAction("Register", "Account", new { area = "" });

    /// <summary>/Admin/Account/Profile → /Account/Profile</summary>
    [HttpGet]
    public IActionResult Profile()
        => RedirectToAction("Profile", "Account", new { area = "" });

    /// <summary>/Admin/Account/AccessDenied → /Account/AccessDenied</summary>
    [HttpGet]
    public IActionResult AccessDenied()
        => RedirectToAction("AccessDenied", "Account", new { area = "" });

    /// <summary>
    /// A GET on the logout URL must never sign the user out (CSRF safety), so it
    /// only sends the visitor back to the login page.
    /// </summary>
    [HttpGet]
    public IActionResult Logout()
        => RedirectToAction("Login", "Account", new { area = "" });

    /// <summary>/Admin/Account → /Account/Login</summary>
    [HttpGet]
    public IActionResult Index()
        => RedirectToAction("Login", "Account", new { area = "" });
}