using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;
using ScholarTrack.ViewModels;

namespace ScholarTrack.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;

    public HomeController(ApplicationDbContext db, UserManager<ApplicationUser> users)
    {
        _db = db;
        _users = users;
    }

    public async Task<IActionResult> Index()
    {
        var user = await _users.GetUserAsync(User);
        var model = new DashboardViewModel { Name = user?.FullName ?? User.Identity?.Name ?? string.Empty };

        if (User.IsInRole(AppRoles.Student))
        {
            var userId = _users.GetUserId(User);
            var mine = _db.Applications.AsNoTracking().Where(a => a.UserId == userId);
            model.Role = AppRoles.Student;
            model.Stats.Add(new("My applications", await mine.CountAsync()));
            model.Stats.Add(new("Drafts", await mine.CountAsync(a => a.Status == ApplicationStatus.Draft)));
            model.Stats.Add(new("In review", await mine.CountAsync(a => a.Status == ApplicationStatus.Submitted || a.Status == ApplicationStatus.UnderReview)));
            model.Stats.Add(new("Needs revision", await mine.CountAsync(a => a.Status == ApplicationStatus.NeedsRevision)));
            model.Stats.Add(new("Approved", await mine.CountAsync(a => a.Status == ApplicationStatus.Approved)));
        }
        else
        {
            var all = _db.Applications.AsNoTracking();
            model.Role = User.IsInRole(AppRoles.Admin) ? AppRoles.Admin : AppRoles.Evaluator;
            model.Stats.Add(new("Awaiting review", await all.CountAsync(a => a.Status == ApplicationStatus.Submitted || a.Status == ApplicationStatus.UnderReview)));
            model.Stats.Add(new("Needs revision", await all.CountAsync(a => a.Status == ApplicationStatus.NeedsRevision)));
            model.Stats.Add(new("Approved scholars", await all.CountAsync(a => a.Status == ApplicationStatus.Approved)));
            model.Stats.Add(new("Rejected", await all.CountAsync(a => a.Status == ApplicationStatus.Rejected)));
            if (model.Role == AppRoles.Admin)
            {
                model.Stats.Add(new("Programs", await _db.Programs.CountAsync()));
                model.Stats.Add(new("User accounts", await _users.Users.CountAsync()));
            }
        }

        return View(model);
    }
}
