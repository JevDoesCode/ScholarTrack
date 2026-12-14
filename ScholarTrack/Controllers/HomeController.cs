using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ScholarTrack.Models;

namespace ScholarTrack.Controllers;

[AllowAnonymous]
public class HomeController : AppController
{
    private readonly UserManager<ApplicationUser> _users;

    public HomeController(UserManager<ApplicationUser> users) => _users = users;

    public async Task<IActionResult> Index()
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToDashboard();
        var admins = await _users.GetUsersInRoleAsync(RoleNames.Admin);
        if (!admins.Any(a => !a.IsDeleted)) return RedirectToAction("Setup", "Account");
        return RedirectToAction("Login", "Account");
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View("StatusPage", 500);

    /// <summary>Rendered for 400-599 responses without a body (403 Access Denied, 404 Not Found...).</summary>
    public IActionResult StatusPage(int code)
    {
        Response.StatusCode = code;
        return View(code);
    }
}
