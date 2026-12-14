using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace ScholarTrack.Controllers;

/// <summary>Shared helpers for all controllers.</summary>
public abstract class AppController : Controller
{
    protected string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

    protected void Flash(string message) => TempData["Flash"] = message;
    protected void FlashError(string message) => TempData["FlashError"] = message;

    protected IActionResult RedirectToDashboard() => RedirectToAction("Index", "Dashboard");

    protected IActionResult SafeRedirect(string? returnUrl, string fallbackAction, string fallbackController)
    {
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return RedirectToAction(fallbackAction, fallbackController);
    }
}
