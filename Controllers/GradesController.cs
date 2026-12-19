using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;
using ScholarTrack.Services;

namespace ScholarTrack.Controllers;

[Authorize]
public class GradesController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;

    public GradesController(ApplicationDbContext db, UserManager<ApplicationUser> users)
    {
        _db = db;
        _users = users;
    }

    private Task<ScholarApplication?> MyScholarshipAsync()
    {
        var userId = _users.GetUserId(User);
        return _db.Applications.Include(a => a.Program)
            .FirstOrDefaultAsync(a => a.UserId == userId && a.Status == ApplicationStatus.Approved);
    }

    private Task<List<TermGrade>> TermRowsAsync(int applicationId) =>
        _db.TermGrades.Where(g => g.ApplicationId == applicationId && g.Term == ScholarOptions.CurrentTerm)
            .OrderBy(g => g.GradeId).ToListAsync();

    // ---------- Student: GWA calculator ----------
    [Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Index()
    {
        var app = await MyScholarshipAsync();
        if (app == null) return View("NotApproved");

        var rows = await TermRowsAsync(app.ApplicationId);
        var model = new GradesViewModel
        {
            Application = app,
            HasGrades = rows.Count > 0,
            IsVerified = rows.Count > 0 && rows.All(r => r.IsVerified),
            Rows = rows.Select(r => new GradeRow { SubjectCode = r.SubjectCode, Units = r.Units, Grade = r.GradeValue }).ToList()
        };
        if (rows.Count > 0)
        {
            model.Gwa = GwaService.Calculate(rows);
            model.Standing = GwaService.Standing(model.Gwa, app.Program!);
        }
        while (model.Rows.Count < Math.Max(6, rows.Count + 2)) model.Rows.Add(new GradeRow());
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Save(List<GradeRow>? rows)
    {
        var app = await MyScholarshipAsync();
        if (app == null) return NotFound();

        var existing = await TermRowsAsync(app.ApplicationId);
        if (existing.Any(g => g.IsVerified))
        {
            TempData["Error"] = "These grades were already verified and can no longer be changed.";
            return RedirectToAction(nameof(Index));
        }

        var clean = new List<GradeRow>();
        foreach (var row in rows ?? new List<GradeRow>())
        {
            var code = row.SubjectCode?.Trim();
            if (string.IsNullOrEmpty(code) && row.Units == null && row.Grade == null) continue;
            if (string.IsNullOrEmpty(code) || code.Length > 30 || row.Units is null or < 1 or > 12 || row.Grade is null or < 1m or > 5m)
            {
                TempData["Error"] = "Each subject needs a code, units from 1 to 12 and a grade from 1.00 to 5.00.";
                return RedirectToAction(nameof(Index));
            }
            clean.Add(new GradeRow { SubjectCode = code, Units = row.Units, Grade = row.Grade });
        }
        if (clean.Count == 0)
        {
            TempData["Error"] = "Enter at least one subject.";
            return RedirectToAction(nameof(Index));
        }

        _db.TermGrades.RemoveRange(existing);
        var saved = clean.Select(r => new TermGrade
        {
            ApplicationId = app.ApplicationId, Term = ScholarOptions.CurrentTerm,
            SubjectCode = r.SubjectCode!, Units = r.Units!.Value, GradeValue = r.Grade!.Value
        }).ToList();
        _db.TermGrades.AddRange(saved);
        await _db.SaveChangesAsync();

        var gwa = GwaService.Calculate(saved);
        TempData["Message"] = $"Saved. GWA {gwa.ToString("0.00", CultureInfo.InvariantCulture)}, {GwaService.Standing(gwa, app.Program!)}.";
        return RedirectToAction(nameof(Index));
    }

    // ---------- Evaluators and admins: verify grades ----------
    [Authorize(Roles = AppRoles.Staff)]
    public async Task<IActionResult> Verification()
    {
        var apps = await _db.Applications.AsNoTracking()
            .Include(a => a.Program).Include(a => a.User).Include(a => a.TermGrades)
            .Where(a => a.Status == ApplicationStatus.Approved).ToListAsync();

        var rows = apps.Select(a =>
        {
            var grades = a.TermGrades.Where(g => g.Term == ScholarOptions.CurrentTerm).ToList();
            var gwa = GwaService.Calculate(grades);
            return new VerificationRow
            {
                Application = a,
                SubjectCount = grades.Count,
                Gwa = gwa,
                Standing = grades.Count > 0 ? GwaService.Standing(gwa, a.Program!) : "No grades",
                IsVerified = grades.Count > 0 && grades.All(g => g.IsVerified)
            };
        }).OrderBy(r => r.IsVerified).ThenBy(r => r.Application.User!.FullName).ToList();

        return View(rows);
    }

    [Authorize(Roles = AppRoles.Staff)]
    public async Task<IActionResult> Review(int id)
    {
        var app = await _db.Applications.AsNoTracking().Include(a => a.Program).Include(a => a.User).Include(a => a.Documents)
            .FirstOrDefaultAsync(a => a.ApplicationId == id && a.Status == ApplicationStatus.Approved);
        if (app == null) return NotFound();

        var rows = await _db.TermGrades.AsNoTracking()
            .Where(g => g.ApplicationId == id && g.Term == ScholarOptions.CurrentTerm).OrderBy(g => g.GradeId).ToListAsync();
        var gwa = GwaService.Calculate(rows);
        return View(new ReviewViewModel
        {
            Application = app, Rows = rows, Gwa = gwa,
            Standing = rows.Count > 0 ? GwaService.Standing(gwa, app.Program!) : "No grades",
            IsVerified = rows.Count > 0 && rows.All(r => r.IsVerified)
        });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Staff)]
    public async Task<IActionResult> Verify(int id, bool verify)
    {
        var rows = await TermRowsAsync(id);
        if (rows.Count == 0)
        {
            TempData["Error"] = "This scholar has not entered any grades yet.";
            return RedirectToAction(nameof(Review), new { id });
        }

        foreach (var row in rows) row.IsVerified = verify;
        await _db.SaveChangesAsync();
        TempData["Message"] = verify ? "Grades verified." : "Grades set back to unverified.";
        return RedirectToAction(nameof(Review), new { id });
    }
}
