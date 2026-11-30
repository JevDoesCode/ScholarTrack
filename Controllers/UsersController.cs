using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Models;
using ScholarTrack.ViewModels;

namespace ScholarTrack.Controllers;

// Admin only: list accounts and create Evaluator or Admin accounts.
[Authorize(Roles = AppRoles.Admin)]
public class UsersController : Controller
{
    private readonly UserManager<ApplicationUser> _users;

    public UsersController(UserManager<ApplicationUser> users)
    {
        _users = users;
    }

    public async Task<IActionResult> Index()
    {
        var accounts = await _users.Users.OrderBy(u => u.Email).ToListAsync();
        var rows = new List<UserRowViewModel>();
        foreach (var user in accounts)
        {
            rows.Add(new UserRowViewModel
            {
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                StudentId = user.StudentId,
                Role = string.Join(", ", await _users.GetRolesAsync(user))
            });
        }
        return View(rows);
    }

    public IActionResult Create() => View(new CreateUserViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateUserViewModel model)
    {
        if (model.Role != AppRoles.Evaluator && model.Role != AppRoles.Admin)
        {
            ModelState.AddModelError(nameof(model.Role), "Choose Evaluator or Admin.");
        }
        if (!ModelState.IsValid) return View(model);

        var user = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            EmailConfirmed = true,
            FullName = model.FullName.Trim()
        };
        var result = await _users.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }

        await _users.AddToRoleAsync(user, model.Role);
        TempData["Message"] = $"{user.FullName} was added as {model.Role}.";
        return RedirectToAction(nameof(Index));
    }
}
