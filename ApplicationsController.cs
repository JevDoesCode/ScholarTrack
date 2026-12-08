using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;
using ScholarTrack.Services;
using ScholarTrack.ViewModels;

namespace ScholarTrack.Controllers;

[Authorize]
public class ApplicationsController : Controller
{
    private const int PageSize = 10;

    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IWebHostEnvironment _env;
    private readonly NotificationService _notify;

    public ApplicationsController(ApplicationDbContext db, UserManager<ApplicationUser> users, IWebHostEnvironment env, NotificationService notify)
    {
        _db = db;
        _users = users;
        _env = env;
        _notify = notify;
    }

    private bool IsStaff => User.IsInRole(AppRoles.Evaluator) || User.IsInRole(AppRoles.Admin);

    private static bool IsEditable(ScholarApplication app) =>
        app.Status == ApplicationStatus.Draft || app.Status == ApplicationStatus.NeedsRevision;

    private static bool IsPending(ScholarApplication app) =>
        app.Status == ApplicationStatus.Submitted || app.Status == ApplicationStatus.UnderReview;

    // ---------- List ----------
    public async Task<IActionResult> Index(string? search, int? programId, ApplicationStatus? status, int page = 1)
    {
        search = search?.Trim();
        IQueryable<ScholarApplication> query = _db.Applications.AsNoTracking().Include(a => a.Program).Include(a => a.User);

        if (IsStaff)
        {
            query = query.Where(a => a.Status != ApplicationStatus.Draft);
        }
        else
        {
            var userId = _users.GetUserId(User);
            query = query.Where(a => a.UserId == userId);
        }

        var overall = await query.CountAsync();

        if (!string.IsNullOrEmpty(search))
        {
            query = int.TryParse(search, out var number)
                ? query.Where(a => a.User!.FullName.Contains(search) || a.StudentId.Contains(search) || a.ApplicationId == number)
                : query.Where(a => a.User!.FullName.Contains(search) || a.StudentId.Contains(search));
        }
        if (programId.HasValue) query = query.Where(a => a.ProgramId == programId.Value);
        if (status.HasValue) query = query.Where(a => a.Status == status.Value);
        query = query.OrderByDescending(a => a.ApplicationId);

        var total = await query.CountAsync();
        var pageCount = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, pageCount);

        var model = new ApplicationListViewModel
        {
            Items = await query.Skip((page - 1) * PageSize).Take(PageSize).ToListAsync(),
            Programs = await _db.Programs.AsNoTracking().OrderBy(p => p.Name).ToListAsync(),
            Search = search,
            ProgramId = programId,
            Status = status,
            Page = page,
            PageSize = PageSize,
            PageCount = pageCount,
            TotalCount = total,
            OverallCount = overall
        };
        return View(model);
    }

    // ---------- Create and edit (students) ----------
    [Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Create()
    {
        var user = await _users.GetUserAsync(User);
        await LoadProgramsAsync();
        return View(new ApplicationInputModel { StudentId = user?.StudentId ?? string.Empty });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Create(ApplicationInputModel input)
    {
        if (!await _db.Programs.AnyAsync(p => p.ProgramId == input.ProgramId))
        {
            ModelState.AddModelError(nameof(input.ProgramId), "Choose a program from the list.");
        }
        if (!ModelState.IsValid)
        {
            await LoadProgramsAsync();
            return View(input);
        }

        var app = new ScholarApplication
        {
            UserId = _users.GetUserId(User)!,
            ProgramId = input.ProgramId,
            StudentId = input.StudentId.Trim(),
            Course = input.Course.Trim(),
            YearLevel = input.YearLevel,
            Gwa = input.Gwa,
            Status = ApplicationStatus.Draft
        };
        _db.Applications.Add(app);
        await _db.SaveChangesAsync();

        TempData["Message"] = "Draft saved. Upload your documents, then submit.";
        return RedirectToAction(nameof(Details), new { id = app.ApplicationId });
    }

    [Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Edit(int id)
    {
        var app = await GetOwnedAsync(id);
        if (app == null) return NotFound();
        if (!IsEditable(app))
        {
            TempData["Error"] = "This application is locked while it is being reviewed.";
            return RedirectToAction(nameof(Details), new { id });
        }

        await LoadProgramsAsync();
        return View(new ApplicationInputModel
        {
            ApplicationId = app.ApplicationId,
            ProgramId = app.ProgramId,
            StudentId = app.StudentId,
            Course = app.Course,
            YearLevel = app.YearLevel,
            Gwa = app.Gwa
        });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Edit(int id, ApplicationInputModel input)
    {
        var app = await GetOwnedAsync(id);
        if (app == null) return NotFound();
        if (!IsEditable(app))
        {
            TempData["Error"] = "This application is locked while it is being reviewed.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (!await _db.Programs.AnyAsync(p => p.ProgramId == input.ProgramId))
        {
            ModelState.AddModelError(nameof(input.ProgramId), "Choose a program from the list.");
        }
        if (!ModelState.IsValid)
        {
            input.ApplicationId = id;
            await LoadProgramsAsync();
            return View(input);
        }

        app.ProgramId = input.ProgramId;
        app.StudentId = input.StudentId.Trim();
        app.Course = input.Course.Trim();
        app.YearLevel = input.YearLevel;
        app.Gwa = input.Gwa;
        await _db.SaveChangesAsync();

        TempData["Message"] = "Changes saved.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------- Details ----------
    public async Task<IActionResult> Details(int id)
    {
        var app = await _db.Applications
            .Include(a => a.Program).Include(a => a.User).Include(a => a.Documents).Include(a => a.Comments).Include(a => a.Scores)
            .FirstOrDefaultAsync(a => a.ApplicationId == id);
        if (app == null) return NotFound();

        if (IsStaff)
        {
            if (app.Status == ApplicationStatus.Draft) return NotFound();
        }
        else if (app.UserId != _users.GetUserId(User))
        {
            return Forbid();
        }
        ViewBag.Criteria = await _db.RubricCriteria.AsNoTracking()
            .Where(c => c.ProgramId == app.ProgramId).OrderBy(c => c.CriterionId).ToListAsync();
        return View(app);
    }

    // ---------- Documents ----------
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> UploadDocument(int id, string documentType, IFormFile? file)
    {
        var app = await GetOwnedAsync(id);
        if (app == null) return NotFound();
        if (!IsEditable(app))
        {
            TempData["Error"] = "Documents cannot be changed while the application is being reviewed.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var error = UploadRules.Validate(file?.FileName, file?.Length ?? 0);
        if (error == null && !ScholarOptions.DocumentTypes.Contains(documentType)) error = "Choose a document type.";
        if (error != null || file == null)
        {
            TempData["Error"] = error ?? "Choose a file to upload.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var folder = Path.Combine(_env.ContentRootPath, "Uploads");
        Directory.CreateDirectory(folder);
        var storedName = Guid.NewGuid().ToString("N") + Path.GetExtension(file.FileName).ToLowerInvariant();
        await using (var stream = System.IO.File.Create(Path.Combine(folder, storedName)))
        {
            await file.CopyToAsync(stream);
        }

        var originalName = Path.GetFileName(file.FileName);
        if (originalName.Length > 255) originalName = originalName[..255];

        _db.Documents.Add(new ApplicationDocument
        {
            ApplicationId = id,
            DocumentType = documentType,
            OriginalFileName = originalName,
            StoredFileName = storedName
        });
        await _db.SaveChangesAsync();

        TempData["Message"] = $"{originalName} was uploaded.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> RemoveDocument(int id)
    {
        var doc = await _db.Documents.Include(d => d.Application).FirstOrDefaultAsync(d => d.DocumentId == id);
        if (doc?.Application == null || doc.Application.UserId != _users.GetUserId(User)) return NotFound();
        if (!IsEditable(doc.Application))
        {
            TempData["Error"] = "Documents cannot be changed while the application is being reviewed.";
            return RedirectToAction(nameof(Details), new { id = doc.ApplicationId });
        }

        doc.IsDeleted = true; // soft delete
        await _db.SaveChangesAsync();
        TempData["Message"] = "Document removed.";
        return RedirectToAction(nameof(Details), new { id = doc.ApplicationId });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Staff)]
    public async Task<IActionResult> VerifyDocument(int id)
    {
        var doc = await _db.Documents.FirstOrDefaultAsync(d => d.DocumentId == id);
        if (doc == null) return NotFound();

        doc.IsVerified = !doc.IsVerified;
        doc.VerifiedBy = doc.IsVerified ? User.Identity?.Name : null;
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Details), new { id = doc.ApplicationId });
    }

    public async Task<IActionResult> DownloadDocument(int id)
    {
        var doc = await _db.Documents.Include(d => d.Application).FirstOrDefaultAsync(d => d.DocumentId == id);
        if (doc?.Application == null) return NotFound();
        if (!IsStaff && doc.Application.UserId != _users.GetUserId(User)) return Forbid();

        var path = Path.Combine(_env.ContentRootPath, "Uploads", doc.StoredFileName);
        if (!System.IO.File.Exists(path)) return NotFound();

        var contentType = Path.GetExtension(doc.StoredFileName).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            _ => "image/jpeg"
        };
        return PhysicalFile(path, contentType);
    }

    // ---------- Submit (students) ----------
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Submit(int id)
    {
        var app = await GetOwnedAsync(id);
        if (app == null) return NotFound();
        if (!IsEditable(app))
        {
            TempData["Error"] = "This application has already been submitted.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var uploaded = app.Documents.Select(d => d.DocumentType).ToHashSet();
        var missing = ScholarOptions.RequiredDocuments.Where(r => !uploaded.Contains(r)).ToList();
        if (missing.Count > 0)
        {
            TempData["Error"] = "Upload the required documents first: " + string.Join(", ", missing) + ".";
            return RedirectToAction(nameof(Details), new { id });
        }

        var program = await _db.Programs.FirstAsync(p => p.ProgramId == app.ProgramId);
        var reasons = EligibilityService.Evaluate(app, program);
        app.IsEligible = reasons.Count == 0;
        app.EligibilityReasons = string.Join("; ", reasons);
        app.Status = ApplicationStatus.Submitted;
        app.SubmittedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        TempData["Message"] = app.IsEligible
            ? "Application submitted."
            : "Application submitted, but it was flagged as ineligible: " + app.EligibilityReasons + ".";
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------- Review (evaluators and admins) ----------
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Staff)]
    public async Task<IActionResult> Review(int id, string decision, string? comment)
    {
        var app = await _db.Applications.FirstOrDefaultAsync(a => a.ApplicationId == id);
        if (app == null || app.Status == ApplicationStatus.Draft) return NotFound();

        comment = comment?.Trim();
        ApplicationStatus? next = decision switch
        {
            "review" when app.Status == ApplicationStatus.Submitted => ApplicationStatus.UnderReview,
            "revision" when IsPending(app) => ApplicationStatus.NeedsRevision,
            "approve" when IsPending(app) => ApplicationStatus.Approved,
            "reject" when IsPending(app) => ApplicationStatus.Rejected,
            _ => null
        };

        if (next == null)
        {
            TempData["Error"] = "That action is not available for this application.";
            return RedirectToAction(nameof(Details), new { id });
        }
        if (next == ApplicationStatus.NeedsRevision && string.IsNullOrEmpty(comment))
        {
            TempData["Error"] = "Add a comment that explains what the student needs to fix.";
            return RedirectToAction(nameof(Details), new { id });
        }

        app.Status = next.Value;
        if (next == ApplicationStatus.Approved || next == ApplicationStatus.Rejected) app.DecidedAt = DateTime.UtcNow;
        if (!string.IsNullOrEmpty(comment)) AddCommentRecord(id, comment);
        _notify.Add(app.UserId, $"Your application #{id} is now {next.Value.Label()}.");
        await _db.SaveChangesAsync();

        TempData["Message"] = $"Status changed to {next.Value.Label()}.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment(int id, string? message)
    {
        var app = await _db.Applications.FirstOrDefaultAsync(a => a.ApplicationId == id);
        if (app == null) return NotFound();
        if (!IsStaff && app.UserId != _users.GetUserId(User)) return Forbid();

        message = message?.Trim();
        if (string.IsNullOrEmpty(message) || message.Length > 1000)
        {
            TempData["Error"] = "Write a comment of up to 1000 characters.";
            return RedirectToAction(nameof(Details), new { id });
        }

        AddCommentRecord(id, message);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Details), new { id });
    }

    // Weighted rubric score: sum(score x weight) / 100.
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Staff)]
    public async Task<IActionResult> SaveScores(int id, List<decimal?> scores)
    {
        var app = await _db.Applications.Include(a => a.Scores).FirstOrDefaultAsync(a => a.ApplicationId == id);
        if (app == null || app.Status == ApplicationStatus.Draft) return NotFound();

        var criteria = await _db.RubricCriteria.Where(c => c.ProgramId == app.ProgramId).OrderBy(c => c.CriterionId).ToListAsync();
        if (scores.Count != criteria.Count || scores.Any(s => s == null || s < 0 || s > 100))
        {
            TempData["Error"] = "Enter a score from 0 to 100 for every criterion.";
            return RedirectToAction(nameof(Details), new { id });
        }

        _db.RubricScores.RemoveRange(app.Scores);
        for (var i = 0; i < criteria.Count; i++)
        {
            _db.RubricScores.Add(new RubricScore { ApplicationId = id, CriterionId = criteria[i].CriterionId, Score = scores[i]!.Value });
        }
        app.RubricScore = Math.Round(criteria.Select((c, i) => scores[i]!.Value * c.Weight / 100m).Sum(), 2);
        await _db.SaveChangesAsync();

        TempData["Message"] = $"Rubric saved. Weighted total {app.RubricScore:0.00} out of 100.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------- Helpers ----------
    private void AddCommentRecord(int applicationId, string message)
    {
        _db.Comments.Add(new ApplicationComment
        {
            ApplicationId = applicationId,
            UserId = _users.GetUserId(User) ?? string.Empty,
            AuthorName = User.Identity?.Name ?? string.Empty,
            AuthorRole = User.IsInRole(AppRoles.Admin) ? AppRoles.Admin
                : User.IsInRole(AppRoles.Evaluator) ? AppRoles.Evaluator : AppRoles.Student,
            Message = message
        });
    }

    private async Task<ScholarApplication?> GetOwnedAsync(int id)
    {
        var userId = _users.GetUserId(User);
        return await _db.Applications.Include(a => a.Documents)
            .FirstOrDefaultAsync(a => a.ApplicationId == id && a.UserId == userId);
    }

    private async Task LoadProgramsAsync()
    {
        var programs = await _db.Programs.AsNoTracking().OrderBy(p => p.Name).ToListAsync();
        ViewBag.Programs = new SelectList(programs, "ProgramId", "Name");
    }
}
