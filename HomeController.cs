using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;
using ScholarTrack.Services;
using ScholarTrack.ViewModels;

namespace ScholarTrack.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly NotificationService _notify;

    public HomeController(ApplicationDbContext db, UserManager<ApplicationUser> users, NotificationService notify)
    {
        _db = db;
        _users = users;
        _notify = notify;
    }

    public async Task<IActionResult> Index()
    {
        var user = await _users.GetUserAsync(User);
        var userId = _users.GetUserId(User) ?? string.Empty;
        var model = new DashboardViewModel { Name = user?.FullName ?? User.Identity?.Name ?? string.Empty };

        if (User.IsInRole(AppRoles.Student))
        {
            var mine = _db.Applications.AsNoTracking().Where(a => a.UserId == userId);
            model.Role = AppRoles.Student;
            model.Stats.Add(new("My applications", await mine.CountAsync()));
            model.Stats.Add(new("Drafts", await mine.CountAsync(a => a.Status == ApplicationStatus.Draft)));
            model.Stats.Add(new("In review", await mine.CountAsync(a => a.Status == ApplicationStatus.Submitted || a.Status == ApplicationStatus.UnderReview)));
            model.Stats.Add(new("Needs revision", await mine.CountAsync(a => a.Status == ApplicationStatus.NeedsRevision)));
            model.Stats.Add(new("Approved", await mine.CountAsync(a => a.Status == ApplicationStatus.Approved)));
            await AddGradeReminderAsync(userId);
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
                model.Stats.Add(new("Stipends on hold", await _db.Disbursements.CountAsync(d => d.PaymentStatus == PaymentStatus.OnHold)));
                model.Stats.Add(new("Unpaid billing statements", await _db.BillingStatements.CountAsync(b => b.Status == BillingStatus.Unpaid)));
                model.Stats.Add(new("User accounts", await _users.Users.CountAsync()));
            }
        }

        model.Announcements = await _db.Announcements.AsNoTracking().OrderByDescending(a => a.CreatedAt).Take(3).ToListAsync();
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> PostAnnouncement(string? title, string? body)
    {
        title = title?.Trim();
        body = body?.Trim();
        if (string.IsNullOrEmpty(title) || title.Length > 120 || string.IsNullOrEmpty(body) || body.Length > 1000)
        {
            TempData["Error"] = "Enter a title (up to 120 characters) and a message (up to 1000 characters).";
            return RedirectToAction(nameof(Index));
        }

        _db.Announcements.Add(new Announcement { Title = title, Body = body, PostedBy = User.Identity?.Name ?? string.Empty });
        await _db.SaveChangesAsync();
        TempData["Message"] = "Announcement posted.";
        return RedirectToAction(nameof(Index));
    }

    // Deadline reminder, generated when a scholar opens the dashboard (at most once a day).
    private async Task AddGradeReminderAsync(string userId)
    {
        var approved = await _db.Applications.AnyAsync(a => a.UserId == userId && a.Status == ApplicationStatus.Approved);
        if (!approved) return;

        var verified = await _db.TermGrades.AnyAsync(g =>
            g.Application!.UserId == userId && g.AcademicTerm == ScholarOptions.CurrentTerm && g.IsGradeVerified);
        if (verified) return;

        var message = $"Reminder: your term grades and grade proof are due {ScholarOptions.GradeDeadline:MMM d, yyyy}.";
        var since = DateTime.UtcNow.AddHours(-24);
        if (await _db.Notifications.AnyAsync(n => n.UserId == userId && n.Message == message && n.CreatedAt > since)) return;

        _notify.Add(userId, message);
        await _db.SaveChangesAsync();
    }
}
