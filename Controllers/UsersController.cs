using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Helpers;
using ScholarTrack.Models;
using ScholarTrack.ViewModels;

namespace ScholarTrack.Controllers;

[Authorize(Roles = RoleNames.Admin)]
public class UsersController : AppController
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly AppDbContext _db;

    public UsersController(UserManager<ApplicationUser> users, AppDbContext db)
    {
        _users = users;
        _db = db;
    }

    private IQueryable<UserRow> Rows() =>
        from u in _db.Users.Where(u => !u.IsDeleted)
        join ur in _db.UserRoles on u.Id equals ur.UserId
        join r in _db.Roles on ur.RoleId equals r.Id
        select new UserRow
        {
            Id = u.Id, FullName = u.FullName, Email = u.Email ?? "", Role = r.Name ?? "",
            StudentId = u.StudentId, CreatedAt = u.CreatedAt
        };

    private async Task<UsersVM> BuildAsync(string? role, string? q, int page, CreateUserVM? form = null)
    {
        var all = Rows();
        var filtered = all;
        if (!string.IsNullOrEmpty(role) && RoleNames.All.Contains(role)) filtered = filtered.Where(r => r.Role == role);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            filtered = filtered.Where(r => r.FullName.Contains(s) || r.Email.Contains(s) || (r.StudentId != null && r.StudentId.Contains(s)));
        }
        return new UsersVM
        {
            Rows = await PagedList<UserRow>.CreateAsync(filtered.OrderBy(r => r.FullName), page, 10),
            All = await all.CountAsync(),
            Students = await all.CountAsync(r => r.Role == RoleNames.Student),
            Evaluators = await all.CountAsync(r => r.Role == RoleNames.Evaluator),
            Admins = await all.CountAsync(r => r.Role == RoleNames.Admin),
            Role = role, Q = q, Form = form ?? new CreateUserVM()
        };
    }

    public async Task<IActionResult> Index(string? role, string? q, int page = 1) => View(await BuildAsync(role, q, page));

    private void AddIdentityErrors(IdentityResult result, string prefix)
    {
        foreach (var e in result.Errors)
            ModelState.AddModelError(e.Code.StartsWith("Password") ? prefix + "Password" : e.Code.Contains("Email") || e.Code.Contains("UserName") ? prefix + "Email" : "", e.Description);
    }

    [HttpPost]
    public async Task<IActionResult> Create([Bind(Prefix = "Form")] CreateUserVM vm)
    {
        if (vm.Role != RoleNames.Evaluator && vm.Role != RoleNames.Admin)
            ModelState.AddModelError("Form.Role", "Staff accounts are Evaluators or Admins. Students register themselves.");

        if (ModelState.IsValid)
        {
            var user = new ApplicationUser
            {
                UserName = vm.Email!.Trim(), Email = vm.Email.Trim(), FullName = vm.FullName!.Trim(),
                EmailConfirmed = true, CreatedAt = DateTime.UtcNow
            };
            var result = await _users.CreateAsync(user, vm.Password!);
            if (result.Succeeded)
            {
                await _users.AddToRoleAsync(user, vm.Role!);
                Flash($"{vm.Role} account created for {user.FullName}.");
                return RedirectToAction(nameof(Index));
            }
            AddIdentityErrors(result, "Form.");
        }
        return View("Index", await BuildAsync(null, null, 1, vm));
    }

    private async Task<EditUserVM?> LoadAsync(string id)
    {
        var user = await _users.FindByIdAsync(id);
        if (user == null || user.IsDeleted) return null;
        var roles = await _users.GetRolesAsync(user);
        return new EditUserVM
        {
            Id = user.Id, FullName = user.FullName, Email = user.Email ?? "", Role = roles.FirstOrDefault(),
            StudentId = user.StudentId, IsSelf = user.Id == CurrentUserId
        };
    }

    public async Task<IActionResult> Edit(string id)
    {
        var vm = await LoadAsync(id);
        return vm == null ? NotFound() : View(vm);
    }

    private async Task<bool> IsLastAdminAsync(ApplicationUser user)
    {
        var admins = await _users.GetUsersInRoleAsync(RoleNames.Admin);
        return admins.Count(a => !a.IsDeleted && a.Id != user.Id) == 0;
    }

    [HttpPost]
    public async Task<IActionResult> Edit(EditUserVM vm)
    {
        var user = await _users.FindByIdAsync(vm.Id);
        if (user == null || user.IsDeleted) return NotFound();
        vm.Email = user.Email ?? "";
        vm.IsSelf = user.Id == CurrentUserId;

        if (string.IsNullOrEmpty(vm.Role) || !RoleNames.All.Contains(vm.Role))
            ModelState.AddModelError("Role", "Choose a role.");

        var currentRoles = await _users.GetRolesAsync(user);
        bool wasAdmin = currentRoles.Contains(RoleNames.Admin);
        if (wasAdmin && vm.Role != RoleNames.Admin && await IsLastAdminAsync(user))
            ModelState.AddModelError("Role", "This is the last Admin. Create another Admin first.");
        if (vm.IsSelf && wasAdmin && vm.Role != RoleNames.Admin)
            ModelState.AddModelError("Role", "You cannot remove your own Admin role.");

        if (!ModelState.IsValid) return View(vm);

        user.FullName = vm.FullName!.Trim();
        user.StudentId = string.IsNullOrWhiteSpace(vm.StudentId) ? null : vm.StudentId.Trim();
        var update = await _users.UpdateAsync(user);
        if (!update.Succeeded) { foreach (var e in update.Errors) ModelState.AddModelError("", e.Description); return View(vm); }

        if (!currentRoles.Contains(vm.Role!) || currentRoles.Count != 1)
        {
            await _users.RemoveFromRolesAsync(user, currentRoles);
            await _users.AddToRoleAsync(user, vm.Role!);
        }

        if (!string.IsNullOrWhiteSpace(vm.NewPassword))
        {
            var token = await _users.GeneratePasswordResetTokenAsync(user);
            var reset = await _users.ResetPasswordAsync(user, token, vm.NewPassword);
            if (!reset.Succeeded)
            {
                foreach (var e in reset.Errors) ModelState.AddModelError("NewPassword", e.Description);
                return View(vm);
            }
        }

        Flash("User updated.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(string id)
    {
        var user = await _users.FindByIdAsync(id);
        if (user == null || user.IsDeleted) return NotFound();
        if (user.Id == CurrentUserId) { FlashError("You cannot delete your own account."); return RedirectToAction(nameof(Index)); }
        if (await _users.IsInRoleAsync(user, RoleNames.Admin) && await IsLastAdminAsync(user))
        { FlashError("This is the last Admin and cannot be deleted."); return RedirectToAction(nameof(Index)); }

        user.IsDeleted = true;
        await _users.UpdateAsync(user);
        Flash($"{user.FullName} was soft deleted and can no longer sign in.");
        return RedirectToAction(nameof(Index));
    }
}
