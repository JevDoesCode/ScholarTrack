using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;
using ScholarTrack.Services;
using ScholarTrack.ViewModels;

namespace ScholarTrack.Controllers;

public class AccountController : AppController
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly AppDbContext _db;
    private readonly ReminderService _reminders;

    public AccountController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn,
        AppDbContext db, ReminderService reminders)
    {
        _users = users;
        _signIn = signIn;
        _db = db;
        _reminders = reminders;
    }

    private async Task<bool> AnyAdminAsync()
    {
        var admins = await _users.GetUsersInRoleAsync(RoleNames.Admin);
        return admins.Any(a => !a.IsDeleted);
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var e in result.Errors)
        {
            bool isPassword = e.Code.StartsWith("Password", StringComparison.OrdinalIgnoreCase);
            bool isEmail = e.Code.Contains("Email", StringComparison.OrdinalIgnoreCase) ||
                           e.Code.Contains("UserName", StringComparison.OrdinalIgnoreCase);
            ModelState.AddModelError(isPassword ? "Password" : isEmail ? "Email" : "", e.Description);
        }
    }

    // ---------- Login ----------

    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToDashboard();
        if (!await AnyAdminAsync()) return RedirectToAction(nameof(Setup));
        return View(new LoginVM { ReturnUrl = returnUrl });
    }

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Login(LoginVM vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var user = await _users.FindByEmailAsync(vm.Email.Trim());
        if (user == null || user.IsDeleted)
        {
            ModelState.AddModelError("", "Invalid email or password.");
            return View(vm);
        }

        var result = await _signIn.PasswordSignInAsync(user, vm.Password, vm.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            await _reminders.GenerateAsync(user.Id);
            if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl)) return LocalRedirect(vm.ReturnUrl);
            return RedirectToDashboard();
        }

        ModelState.AddModelError("", result.IsLockedOut
            ? "Too many failed attempts. Try again in a few minutes."
            : "Invalid email or password.");
        return View(vm);
    }

    // ---------- Student registration ----------

    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> Register()
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToDashboard();
        if (!await AnyAdminAsync()) return RedirectToAction(nameof(Setup));
        return View(new RegisterVM());
    }

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Register(RegisterVM vm)
    {
        if (!await AnyAdminAsync()) return RedirectToAction(nameof(Setup));

        var studentId = vm.StudentId?.Trim() ?? "";
        if (ModelState.IsValid && await _db.Users.AnyAsync(u => u.StudentId == studentId && !u.IsDeleted))
            ModelState.AddModelError(nameof(vm.StudentId), "This student ID is already registered.");
        if (!ModelState.IsValid) return View(vm);

        var user = new ApplicationUser
        {
            UserName = vm.Email.Trim(),
            Email = vm.Email.Trim(),
            FullName = vm.FullName.Trim(),
            StudentId = studentId
        };

        var result = await _users.CreateAsync(user, vm.Password);
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            return View(vm);
        }

        await _users.AddToRoleAsync(user, RoleNames.Student);
        await _signIn.SignInAsync(user, isPersistent: false);
        return RedirectToDashboard();
    }

    // ---------- First run: create the first administrator ----------

    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> Setup()
    {
        if (await AnyAdminAsync()) return RedirectToAction(nameof(Login));
        return View(new SetupVM());
    }

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Setup(SetupVM vm)
    {
        if (await AnyAdminAsync()) return RedirectToAction(nameof(Login));
        if (!ModelState.IsValid) return View(vm);

        var user = new ApplicationUser
        {
            UserName = vm.Email.Trim(),
            Email = vm.Email.Trim(),
            FullName = vm.FullName.Trim(),
            EmailConfirmed = true
        };

        var result = await _users.CreateAsync(user, vm.Password);
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            return View(vm);
        }

        await _users.AddToRoleAsync(user, RoleNames.Admin);
        await _signIn.SignInAsync(user, isPersistent: false);
        Flash("Administrator account created. Start by adding a scholarship program.");
        return RedirectToAction("Index", "Programs");
    }

    // ---------- Logout / access denied ----------

    [Authorize, HttpPost]
    public async Task<IActionResult> Logout()
    {
        await _signIn.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View("~/Views/Home/StatusPage.cshtml", 403);
    }
}
