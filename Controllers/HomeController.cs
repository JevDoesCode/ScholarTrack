using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;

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
        ViewBag.Name = user?.FullName ?? User.Identity?.Name;
        var stats = new Dictionary<string, int>();

        if (User.IsInRole(AppRoles.Student))
        {
            var mine = _db.Applications.AsNoTracking().Where(a => a.UserId == user!.Id);
            stats["My applications"] = await mine.CountAsync();
            stats["Drafts"] = await mine.CountAsync(a => a.Status == ApplicationStatus.Draft);
            stats["In review"] = await mine.CountAsync(a => a.Status == ApplicationStatus.Submitted);
            stats["Needs revision"] = await mine.CountAsync(a => a.Status == ApplicationStatus.NeedsRevision);
            stats["Approved"] = await mine.CountAsync(a => a.Status == ApplicationStatus.Approved);
        }
        else
        {
            var all = _db.Applications.AsNoTracking();
            stats["Awaiting review"] = await all.CountAsync(a => a.Status == ApplicationStatus.Submitted);
            stats["Needs revision"] = await all.CountAsync(a => a.Status == ApplicationStatus.NeedsRevision);
            stats["Approved scholars"] = await all.CountAsync(a => a.Status == ApplicationStatus.Approved);
            stats["Rejected"] = await all.CountAsync(a => a.Status == ApplicationStatus.Rejected);
            if (User.IsInRole(AppRoles.Admin))
                stats["Stipends on hold"] = await _db.Disbursements.CountAsync(d => d.Status == PaymentStatus.OnHold);
        }
        return View(stats);
    }
}
