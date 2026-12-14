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
public class DashboardController : AppController
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly ActivityService _activity;
    private readonly ReminderService _reminders;

    public DashboardController(AppDbContext db, UserManager<ApplicationUser> users,
        ActivityService activity, ReminderService reminders)
    {
        _db = db;
        _users = users;
        _activity = activity;
        _reminders = reminders;
    }

    public async Task<IActionResult> Index()
    {
        var user = await _users.GetUserAsync(User);
        if (user == null) return RedirectToAction("Login", "Account");

        await _reminders.GenerateAsync(user.Id);

        if (User.IsInRole(RoleNames.Admin)) return View("Admin", await BuildAdmin(user));
        if (User.IsInRole(RoleNames.Evaluator)) return View("Evaluator", await BuildEvaluator(user));
        return View("Student", await BuildStudent(user));
    }

    private static readonly string[] Open = { AppStatus.Submitted, AppStatus.UnderReview };

    private async Task<List<QueueRow>> QueueAsync(int take)
    {
        return await _db.Applications
            .Where(a => a.Status == AppStatus.Submitted || a.Status == AppStatus.UnderReview)
            .OrderBy(a => a.SubmittedAt)
            .Take(take)
            .Select(a => new QueueRow
            {
                ApplicationId = a.ApplicationId,
                Name = a.User!.FullName,
                StudentId = a.StudentId,
                Program = a.Program!.Name,
                Gwa = a.Gwa,
                Status = a.Status,
                IsEligible = a.IsEligible,
                SubmittedAt = a.SubmittedAt
            }).ToListAsync();
    }

    private async Task<AdminDashboardVM> BuildAdmin(ApplicationUser user)
    {
        var week = DateTime.UtcNow.AddDays(-7);
        var apps = _db.Applications.Where(a => a.Status != AppStatus.Draft);
        return new AdminDashboardVM
        {
            FirstName = Helpers.Fmt.FirstName(user.FullName),
            Awaiting = await apps.CountAsync(a => a.Status == AppStatus.Submitted || a.Status == AppStatus.UnderReview),
            AwaitingNew = await apps.CountAsync(a => (a.Status == AppStatus.Submitted || a.Status == AppStatus.UnderReview) && a.SubmittedAt >= week),
            NeedsRevision = await apps.CountAsync(a => a.Status == AppStatus.NeedsRevision),
            Approved = await apps.CountAsync(a => a.Status == AppStatus.Approved),
            ApprovedNew = await apps.CountAsync(a => a.Status == AppStatus.Approved && a.DecidedAt >= week),
            OnHold = await _db.Disbursements.CountAsync(d => d.PaymentStatus == PayStatus.OnHold),
            TotalApps = await apps.CountAsync(),
            InReview = await apps.CountAsync(a => a.Status == AppStatus.Submitted || a.Status == AppStatus.UnderReview),
            Rejected = await apps.CountAsync(a => a.Status == AppStatus.Rejected),
            Queue = await QueueAsync(5),
            Activity = await _activity.RecentAsync(includeFinance: true, take: 5),
            Announcements = await _db.Announcements.OrderByDescending(a => a.CreatedAt).Take(3).ToListAsync()
        };
    }

    private async Task<EvaluatorDashboardVM> BuildEvaluator(ApplicationUser user)
    {
        return new EvaluatorDashboardVM
        {
            FirstName = Helpers.Fmt.FirstName(user.FullName),
            Awaiting = await _db.Applications.CountAsync(a => a.Status == AppStatus.Submitted || a.Status == AppStatus.UnderReview),
            NeedsRevision = await _db.Applications.CountAsync(a => a.Status == AppStatus.NeedsRevision),
            GradesToVerify = await _db.TermRecords.CountAsync(t => !t.IsGradeVerified && t.Application!.Status == AppStatus.Approved),
            Queue = await QueueAsync(5),
            Activity = await _activity.RecentAsync(includeFinance: false, take: 5),
            Announcements = await _db.Announcements.OrderByDescending(a => a.CreatedAt).Take(3).ToListAsync()
        };
    }

    private async Task<StudentDashboardVM> BuildStudent(ApplicationUser user)
    {
        var app = await _db.Applications
            .Include(a => a.Program)
            .Where(a => a.UserId == user.Id)
            .OrderByDescending(a => a.Status == AppStatus.Approved)
            .ThenByDescending(a => a.CreatedAt)
            .FirstOrDefaultAsync();

        TermRecord? latest = null;
        decimal? delta = null, cumulative = null;
        int termCount = 0;
        Disbursement? next = null;
        string? lastComment = null;

        if (app != null)
        {
            var terms = await _db.TermRecords.Include(t => t.Grades)
                .Where(t => t.ApplicationId == app.ApplicationId)
                .OrderByDescending(t => t.TermRecordId).ToListAsync();
            termCount = terms.Count;
            latest = terms.FirstOrDefault();
            if (terms.Count >= 2) delta = terms[0].ComputedGwa - terms[1].ComputedGwa;
            if (terms.Count > 0)
                cumulative = GwaCalculator.Compute(terms.SelectMany(t => t.Grades).Select(g => (g.GradeValue, g.Units)));

            next = await _db.Disbursements
                .Where(d => d.ApplicationId == app.ApplicationId &&
                            (d.PaymentStatus == PayStatus.Pending || d.PaymentStatus == PayStatus.OnHold))
                .OrderBy(d => d.ScheduledDate).FirstOrDefaultAsync();

            if (app.Status == AppStatus.NeedsRevision)
            {
                lastComment = await _db.Comments
                    .Where(c => c.ApplicationId == app.ApplicationId && c.UserId != user.Id)
                    .OrderByDescending(c => c.CreatedAt).Select(c => c.Message).FirstOrDefaultAsync();
            }
        }

        var today = DateTime.UtcNow.Date;
        var deadline = await _db.Announcements
            .Where(a => a.DeadlineAt != null && a.DeadlineAt >= today)
            .OrderBy(a => a.DeadlineAt).FirstOrDefaultAsync();

        return new StudentDashboardVM
        {
            FirstName = Helpers.Fmt.FirstName(user.FullName),
            App = app,
            LatestTerm = latest,
            GwaDelta = delta,
            Cumulative = cumulative,
            TermCount = termCount,
            NextStipend = next,
            NextDeadlineTitle = deadline?.Title,
            NextDeadline = deadline?.DeadlineAt,
            LastEvaluatorComment = lastComment,
            Notifications = await _db.Notifications.Where(n => n.UserId == user.Id)
                .OrderByDescending(n => n.CreatedAt).Take(4).ToListAsync(),
            Announcements = await _db.Announcements.OrderByDescending(a => a.CreatedAt).Take(3).ToListAsync()
        };
    }
}
