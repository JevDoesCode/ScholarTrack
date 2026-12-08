using System.Globalization;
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
public class GradesController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IWebHostEnvironment _env;
    private readonly NotificationService _notify;

    public GradesController(ApplicationDbContext db, UserManager<ApplicationUser> users, IWebHostEnvironment env, NotificationService notify)
    {
        _db = db;
        _users = users;
        _env = env;
        _notify = notify;
    }

    private Task<ScholarApplication?> MyScholarshipAsync()
    {
        var userId = _users.GetUserId(User);
        return _db.Applications.Include(a => a.Program).Include(a => a.Documents)
            .FirstOrDefaultAsync(a => a.UserId == userId && a.Status == ApplicationStatus.Approved);
    }

    private static GradesViewModel Build(ScholarApplication app, List<TermGrade> rows, bool pad)
    {
        var model = new GradesViewModel
        {
            Application = app,
            Term = ScholarOptions.CurrentTerm,
            HasGrades = rows.Count > 0,
            IsVerified = rows.Count > 0 && rows.All(r => r.IsGradeVerified),
            UnitsTotal = rows.Sum(r => r.Units),
            Proofs = app.Documents.Where(d => d.DocumentType == ScholarOptions.GradeProofType).ToList(),
            Rows = rows.Select(r => new GradeRowInput { SubjectCode = r.SubjectCode, Units = r.Units, Grade = r.GradeValue }).ToList()
        };
        if (rows.Count > 0 && app.Program != null)
        {
            model.Gwa = GwaService.Calculate(rows);
            model.StandingLabel = GwaService.StandingFor(model.Gwa, app.Program).Label();
        }
        if (pad)
        {
            while (model.Rows.Count < Math.Max(6, rows.Count + 3)) model.Rows.Add(new GradeRowInput());
        }
        return model;
    }

    private Task<List<TermGrade>> TermRowsAsync(int applicationId) =>
        _db.TermGrades.Where(g => g.ApplicationId == applicationId && g.AcademicTerm == ScholarOptions.CurrentTerm)
            .OrderBy(g => g.GradeId).ToListAsync();

    // ---------- Student: GWA calculator ----------
    [Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Index()
    {
        var app = await MyScholarshipAsync();
        if (app == null) return View("NotApproved");
        return View(Build(app, await TermRowsAsync(app.ApplicationId), pad: true));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Save(List<GradeRowInput>? rows)
    {
        var app = await MyScholarshipAsync();
        if (app == null) return NotFound();

        var existing = await TermRowsAsync(app.ApplicationId);
        if (existing.Any(g => g.IsGradeVerified))
        {
            TempData["Error"] = "These grades were already verified by an evaluator and can no longer be changed.";
            return RedirectToAction(nameof(Index));
        }

        var clean = new List<GradeRowInput>();
        foreach (var row in rows ?? new List<GradeRowInput>())
        {
            var code = row.SubjectCode?.Trim();
            if (string.IsNullOrEmpty(code) && row.Units == null && row.Grade == null) continue;
            if (string.IsNullOrEmpty(code) || code.Length > 30 || row.Units is null or < 1 or > 12 || row.Grade is null or < 1m or > 5m)
            {
                TempData["Error"] = "Each subject needs a code, units from 1 to 12 and a grade from 1.00 to 5.00.";
                return RedirectToAction(nameof(Index));
            }
            clean.Add(new GradeRowInput { SubjectCode = code, Units = row.Units, Grade = row.Grade });
        }
        if (clean.Count == 0)
        {
            TempData["Error"] = "Enter at least one subject.";
            return RedirectToAction(nameof(Index));
        }

        foreach (var old in existing) old.IsDeleted = true; // soft delete the previous entry
        var saved = clean.Select(r => new TermGrade
        {
            ApplicationId = app.ApplicationId,
            AcademicTerm = ScholarOptions.CurrentTerm,
            SubjectCode = r.SubjectCode!,
            Units = r.Units!.Value,
            GradeValue = r.Grade!.Value
        }).ToList();
        _db.TermGrades.AddRange(saved);
        await _db.SaveChangesAsync();

        var gwa = GwaService.Calculate(saved);
        TempData["Message"] = $"Saved. GWA {gwa.ToString("0.00", CultureInfo.InvariantCulture)}, {GwaService.StandingFor(gwa, app.Program!).Label()}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> UploadProof(IFormFile? file)
    {
        var app = await MyScholarshipAsync();
        if (app == null) return NotFound();

        var (error, stored, original) = await FileStorage.SaveAsync(file, _env.ContentRootPath);
        if (error != null)
        {
            TempData["Error"] = error;
            return RedirectToAction(nameof(Index));
        }

        _db.Documents.Add(new ApplicationDocument
        {
            ApplicationId = app.ApplicationId,
            DocumentType = ScholarOptions.GradeProofType,
            OriginalFileName = original,
            StoredFileName = stored
        });
        await _db.SaveChangesAsync();
        TempData["Message"] = "Grade proof uploaded.";
        return RedirectToAction(nameof(Index));
    }

    // ---------- Evaluators and admins: verify grades ----------
    [Authorize(Roles = AppRoles.Staff)]
    public async Task<IActionResult> Verification()
    {
        var apps = await _db.Applications.AsNoTracking()
            .Include(a => a.Program).Include(a => a.User).Include(a => a.Documents).Include(a => a.TermGrades)
            .Where(a => a.Status == ApplicationStatus.Approved).ToListAsync();

        var rows = apps.Select(a =>
        {
            var grades = a.TermGrades.Where(g => g.AcademicTerm == ScholarOptions.CurrentTerm).ToList();
            var gwa = GwaService.Calculate(grades);
            return new VerificationRow
            {
                Application = a,
                HasGrades = grades.Count > 0,
                Gwa = gwa,
                StandingLabel = grades.Count > 0 ? GwaService.StandingFor(gwa, a.Program!).Label() : string.Empty,
                IsVerified = grades.Count > 0 && grades.All(g => g.IsGradeVerified),
                HasProof = a.Documents.Any(d => d.DocumentType == ScholarOptions.GradeProofType)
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
            .Where(g => g.ApplicationId == id && g.AcademicTerm == ScholarOptions.CurrentTerm).OrderBy(g => g.GradeId).ToListAsync();
        return View(Build(app, rows, pad: false));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Staff)]
    public async Task<IActionResult> Verify(int id, bool verify)
    {
        var app = await _db.Applications.Include(a => a.Documents)
            .FirstOrDefaultAsync(a => a.ApplicationId == id && a.Status == ApplicationStatus.Approved);
        if (app == null) return NotFound();

        var rows = await TermRowsAsync(id);
        if (rows.Count == 0)
        {
            TempData["Error"] = "This scholar has not entered any grades yet.";
            return RedirectToAction(nameof(Review), new { id });
        }
        if (verify && !app.Documents.Any(d => d.DocumentType == ScholarOptions.GradeProofType))
        {
            TempData["Error"] = "The student has not uploaded a grade proof yet.";
            return RedirectToAction(nameof(Review), new { id });
        }

        foreach (var row in rows) row.IsGradeVerified = verify;
        _notify.Add(app.UserId, verify ? "Your term grades were verified." : "Your term grades were set back to unverified.");
        await _db.SaveChangesAsync();

        TempData["Message"] = verify ? "Grades verified." : "Grades set back to unverified.";
        return RedirectToAction(nameof(Review), new { id });
    }
}
