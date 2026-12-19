using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;
using ScholarTrack.Services;

namespace ScholarTrack.Controllers;

[Authorize]
public class ApplicationsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IWebHostEnvironment _env;

    public ApplicationsController(ApplicationDbContext db, UserManager<ApplicationUser> users, IWebHostEnvironment env)
    {
        _db = db;
        _users = users;
        _env = env;
    }

    private Task<ScholarApplication?> LoadAsync(int id) =>
        _db.Applications.Include(a => a.Program).Include(a => a.User).Include(a => a.Documents)
            .FirstOrDefaultAsync(a => a.ApplicationId == id);

    private bool CanView(ScholarApplication a) =>
        !User.IsInRole(AppRoles.Student) || a.UserId == _users.GetUserId(User);

    private static bool IsEditable(ScholarApplication a) =>
        a.Status == ApplicationStatus.Draft || a.Status == ApplicationStatus.NeedsRevision;

    public async Task<IActionResult> Index(ApplicationStatus? status)
    {
        IQueryable<ScholarApplication> query = _db.Applications.AsNoTracking().Include(a => a.Program).Include(a => a.User);
        if (User.IsInRole(AppRoles.Student))
        {
            var userId = _users.GetUserId(User);
            query = query.Where(a => a.UserId == userId);
        }
        if (status.HasValue) query = query.Where(a => a.Status == status.Value);

        ViewBag.Status = status;
        return View(await query.OrderByDescending(a => a.ApplicationId).ToListAsync());
    }

    [HttpGet, Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Create()
    {
        ViewBag.Programs = await _db.Programs.AsNoTracking().OrderBy(p => p.Name).ToListAsync();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Create(int programId, string? course, int yearLevel, decimal gwa)
    {
        course = course?.Trim();
        if (!await _db.Programs.AnyAsync(p => p.ProgramId == programId) || string.IsNullOrEmpty(course) ||
            yearLevel < 1 || yearLevel > 5 || gwa < 1m || gwa > 5m)
        {
            TempData["Error"] = "Pick a program, enter your course, a year level from 1 to 5 and a GWA from 1.00 to 5.00.";
            return RedirectToAction(nameof(Create));
        }

        var user = await _users.GetUserAsync(User);
        var app = new ScholarApplication
        {
            UserId = user!.Id, StudentId = user.StudentId, ProgramId = programId,
            Course = course, YearLevel = yearLevel, Gwa = gwa
        };
        _db.Applications.Add(app);
        await _db.SaveChangesAsync();
        TempData["Message"] = "Draft saved. Upload both documents, then submit.";
        return RedirectToAction(nameof(Details), new { id = app.ApplicationId });
    }

    public async Task<IActionResult> Details(int id)
    {
        var app = await LoadAsync(id);
        if (app == null) return NotFound();
        if (!CanView(app)) return Forbid();
        return View(app);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Upload(int id, string documentType, IFormFile? file)
    {
        var app = await LoadAsync(id);
        if (app == null) return NotFound();
        if (!CanView(app)) return Forbid();
        if (!IsEditable(app) || !ScholarOptions.RequiredDocs.Contains(documentType))
        {
            TempData["Error"] = "Documents can only be changed while the application is a draft or needs revision.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var (error, stored, original) = await FileStorage.SaveAsync(file, _env.ContentRootPath);
        if (error != null)
        {
            TempData["Error"] = error;
            return RedirectToAction(nameof(Details), new { id });
        }

        _db.Documents.RemoveRange(app.Documents.Where(d => d.DocumentType == documentType));
        _db.Documents.Add(new ApplicationDocument
        {
            ApplicationId = id, DocumentType = documentType, OriginalFileName = original, StoredFileName = stored
        });
        await _db.SaveChangesAsync();
        TempData["Message"] = $"{documentType} uploaded.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Submit(int id)
    {
        var app = await LoadAsync(id);
        if (app == null) return NotFound();
        if (!CanView(app)) return Forbid();
        if (!IsEditable(app))
        {
            TempData["Error"] = "This application was already submitted.";
            return RedirectToAction(nameof(Details), new { id });
        }
        if (!ScholarOptions.RequiredDocs.All(t => app.Documents.Any(d => d.DocumentType == t)))
        {
            TempData["Error"] = "Upload both documents before you submit.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // Eligibility rules run on submit. An ineligible application can still be submitted but is flagged.
        var reasons = EligibilityService.Check(app, app.Program!);
        app.IsEligible = reasons.Count == 0;
        app.EligibilityNote = string.Join("; ", reasons);
        app.Status = ApplicationStatus.Submitted;
        app.SubmittedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        TempData["Message"] = app.IsEligible ? "Application submitted." : $"Application submitted and flagged as ineligible: {app.EligibilityNote}.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Staff)]
    public async Task<IActionResult> Verify(int documentId, bool verify)
    {
        var doc = await _db.Documents.FirstOrDefaultAsync(d => d.DocumentId == documentId);
        if (doc == null) return NotFound();
        doc.IsVerified = verify;
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Details), new { id = doc.ApplicationId });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Staff)]
    public async Task<IActionResult> Decide(int id, string decision, string? note)
    {
        var app = await LoadAsync(id);
        if (app == null) return NotFound();
        if (app.Status != ApplicationStatus.Submitted)
        {
            TempData["Error"] = "Only submitted applications can be decided.";
            return RedirectToAction(nameof(Details), new { id });
        }

        note = note?.Trim() ?? string.Empty;
        switch (decision)
        {
            case "approve":
                if (!User.IsInRole(AppRoles.Admin))
                {
                    TempData["Error"] = "Only an Admin can approve the award.";
                    return RedirectToAction(nameof(Details), new { id });
                }
                if (!ScholarOptions.RequiredDocs.All(t => app.Documents.Any(d => d.DocumentType == t && d.IsVerified)))
                {
                    TempData["Error"] = "Verify both documents before approving.";
                    return RedirectToAction(nameof(Details), new { id });
                }
                app.Status = ApplicationStatus.Approved;
                break;
            case "revise":
                app.Status = ApplicationStatus.NeedsRevision;
                break;
            case "reject":
                app.Status = ApplicationStatus.Rejected;
                break;
            default:
                return BadRequest();
        }

        app.EvaluatorNote = note;
        await _db.SaveChangesAsync();
        TempData["Message"] = $"Application marked {app.Status}.";
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Download(int documentId)
    {
        var doc = await _db.Documents.Include(d => d.Application).FirstOrDefaultAsync(d => d.DocumentId == documentId);
        if (doc == null) return NotFound();
        if (!CanView(doc.Application!)) return Forbid();

        var path = Path.Combine(_env.ContentRootPath, "Uploads", doc.StoredFileName);
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, "application/octet-stream", doc.OriginalFileName);
    }
}
