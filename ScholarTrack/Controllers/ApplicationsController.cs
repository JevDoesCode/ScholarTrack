using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Helpers;
using ScholarTrack.Models;
using ScholarTrack.Services;
using ScholarTrack.ViewModels;

namespace ScholarTrack.Controllers;

[Authorize]
public class ApplicationsController : AppController
{
    private readonly AppDbContext _db;
    private readonly FileStorageService _files;
    private readonly NotificationService _notes;
    private readonly DisbursementService _disb;

    public ApplicationsController(AppDbContext db, FileStorageService files, NotificationService notes, DisbursementService disb)
    {
        _db = db;
        _files = files;
        _notes = notes;
        _disb = disb;
    }

    // =====================================================================
    //  STUDENT
    // =====================================================================

    [Authorize(Roles = RoleNames.Student)]
    public async Task<IActionResult> Index(string? status)
    {
        var all = await _db.Applications.Include(a => a.Program)
            .Where(a => a.UserId == CurrentUserId)
            .OrderByDescending(a => a.CreatedAt).ToListAsync();

        var items = string.IsNullOrEmpty(status) ? all : all.Where(a => a.Status == status).ToList();
        return View(new MyApplicationsVM
        {
            Items = items,
            Total = all.Count,
            Status = status,
            Counts = all.GroupBy(a => a.Status).ToDictionary(g => g.Key, g => g.Count())
        });
    }

    private static bool IsEditable(ScholarApplication a)
        => a.Status == AppStatus.Draft || a.Status == AppStatus.NeedsRevision;

    private async Task PopulateFormAsync(AppFormVM vm, ScholarApplication? app = null)
    {
        vm.Programs = await _db.Programs.OrderBy(p => p.Name).Select(p => new ProgramOption
        {
            ProgramId = p.ProgramId,
            Name = p.Name,
            MaxGwa = p.MaxGwa,
            Courses = p.AllowedCourses,
            MinYear = p.MinYearLevel,
            MaxYear = p.MaxYearLevel
        }).ToListAsync();

        if (app != null)
        {
            vm.Status = app.Status;
            var docs = app.Documents.Where(d => !d.IsDeleted).ToList();
            vm.CorDoc = docs.OrderByDescending(d => d.DocumentId).FirstOrDefault(d => d.DocumentType == DocTypes.Cor);
            vm.GradeSlipDoc = docs.OrderByDescending(d => d.DocumentId).FirstOrDefault(d => d.DocumentType == DocTypes.GradeSlip);
        }
    }

    [Authorize(Roles = RoleNames.Student)]
    public async Task<IActionResult> Form(int? id)
    {
        var vm = new AppFormVM();
        ScholarApplication? app = null;
        if (id != null)
        {
            app = await _db.Applications.Include(a => a.Documents)
                .FirstOrDefaultAsync(a => a.ApplicationId == id && a.UserId == CurrentUserId);
            if (app == null) return NotFound();
            if (!IsEditable(app)) return RedirectToAction(nameof(Details), new { id });

            vm.ApplicationId = app.ApplicationId;
            vm.ProgramId = app.ProgramId;
            vm.StudentId = app.StudentId;
            vm.Course = app.Course;
            vm.YearLevel = app.YearLevel;
            vm.Gwa = app.Gwa > 0 ? app.Gwa : null;
        }
        else
        {
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == CurrentUserId);
            vm.StudentId = user?.StudentId ?? "";
        }

        await PopulateFormAsync(vm, app);
        return View(vm);
    }

    [Authorize(Roles = RoleNames.Student), HttpPost]
    public async Task<IActionResult> Form(AppFormVM vm, IFormFile? cor, IFormFile? gradeSlip, string? command)
    {
        bool submit = command == "submit";
        ScholarApplication? app = null;

        if (vm.ApplicationId != null)
        {
            app = await _db.Applications.Include(a => a.Documents)
                .FirstOrDefaultAsync(a => a.ApplicationId == vm.ApplicationId && a.UserId == CurrentUserId);
            if (app == null) return NotFound();
            if (!IsEditable(app)) return RedirectToAction(nameof(Details), new { id = app.ApplicationId });
        }

        vm.StudentId = (vm.StudentId ?? "").Trim();
        vm.Course = (vm.Course ?? "").Trim();

        var program = await _db.Programs.FirstOrDefaultAsync(p => p.ProgramId == vm.ProgramId);
        if (program == null) ModelState.AddModelError(nameof(vm.ProgramId), "Choose a scholarship program.");

        if (vm.Gwa != null && (vm.Gwa < 1.00m || vm.Gwa > 5.00m))
            ModelState.AddModelError(nameof(vm.Gwa), "GWA must be between 1.00 and 5.00.");
        if (vm.YearLevel < 1 || vm.YearLevel > 10)
            ModelState.AddModelError(nameof(vm.YearLevel), "Enter a valid year level.");

        if (submit)
        {
            if (vm.StudentId.Length == 0) ModelState.AddModelError(nameof(vm.StudentId), "Enter your student ID.");
            if (vm.Course.Length == 0) ModelState.AddModelError(nameof(vm.Course), "Enter your course.");
            if (vm.Gwa == null) ModelState.AddModelError(nameof(vm.Gwa), "Enter your GWA.");
        }

        if (app == null && program != null)
        {
            bool dup = await _db.Applications.AnyAsync(a => a.UserId == CurrentUserId && a.ProgramId == vm.ProgramId && a.Status != AppStatus.Rejected);
            if (dup) ModelState.AddModelError(nameof(vm.ProgramId), "You already have an application for this program.");
        }

        bool hasCorUpload = cor != null && cor.Length > 0;
        bool hasSlipUpload = gradeSlip != null && gradeSlip.Length > 0;
        if (hasCorUpload)
        {
            var err = await _files.ValidateAsync(cor);
            if (err != null) ModelState.AddModelError("cor", err);
        }
        if (hasSlipUpload)
        {
            var err = await _files.ValidateAsync(gradeSlip);
            if (err != null) ModelState.AddModelError("gradeSlip", err);
        }

        var existing = app?.Documents.Where(d => !d.IsDeleted).ToList() ?? new List<ApplicationDocument>();
        bool hasCor = hasCorUpload || existing.Any(d => d.DocumentType == DocTypes.Cor);
        bool hasSlip = hasSlipUpload || existing.Any(d => d.DocumentType == DocTypes.GradeSlip);
        if (submit && !hasCor) ModelState.AddModelError("cor", "Upload your Certificate of Registration.");
        if (submit && !hasSlip) ModelState.AddModelError("gradeSlip", "Upload your grade slip.");

        if (!ModelState.IsValid)
        {
            await PopulateFormAsync(vm, app);
            return View(vm);
        }

        var now = DateTime.UtcNow;
        if (app == null)
        {
            app = new ScholarApplication { UserId = CurrentUserId, CreatedAt = now };
            _db.Applications.Add(app);
        }

        app.ProgramId = vm.ProgramId;
        app.StudentId = vm.StudentId;
        app.Course = vm.Course;
        app.YearLevel = vm.YearLevel;
        app.Gwa = vm.Gwa ?? 0m;
        app.UpdatedAt = now;

        if (hasCorUpload && !await AttachAsync(app, DocTypes.Cor, cor!)) goto uploadFailed;
        if (hasSlipUpload && !await AttachAsync(app, DocTypes.GradeSlip, gradeSlip!)) goto uploadFailed;

        app.RequirementStatus = RequirementRules.Compute(app.Documents);

        if (submit)
        {
            var elig = EligibilityRules.Evaluate(program!, app.Course, app.YearLevel, app.Gwa);
            app.IsEligible = elig.IsEligible;
            app.EligibilityNotes = elig.Notes;
            app.Status = AppStatus.Submitted;
            app.SubmittedAt = now;
        }

        await _db.SaveChangesAsync();

        if (submit)
        {
            var user = await _db.Users.FirstAsync(u => u.Id == CurrentUserId);
            await _notes.AddForRoleAsync(RoleNames.Evaluator,
                $"{user.FullName} submitted an application to {program!.Name}.", $"/Review/Case/{app.ApplicationId}");
            _notes.Add(CurrentUserId, $"Your application #{app.ApplicationId} to {program.Name} was submitted.", $"/Applications/Details/{app.ApplicationId}");
            await _db.SaveChangesAsync();
            Flash("Application submitted. We will notify you as soon as it is reviewed.");
            return RedirectToAction(nameof(Details), new { id = app.ApplicationId });
        }

        Flash("Draft saved. You can resume it any time.");
        return RedirectToAction(nameof(Form), new { id = app.ApplicationId });

    uploadFailed:
        ModelState.AddModelError("", "A file could not be stored. Please try again.");
        await PopulateFormAsync(vm, app.ApplicationId == 0 ? null : app);
        return View(vm);
    }

    /// <summary>Stores the file and replaces the previous document of the same type (soft delete).</summary>
    private async Task<bool> AttachAsync(ScholarApplication app, string type, IFormFile file)
    {
        var saved = await _files.SaveAsync(file);
        if (!saved.Ok) return false;

        foreach (var old in app.Documents.Where(d => d.DocumentType == type && !d.IsDeleted))
            old.IsDeleted = true;

        app.Documents.Add(new ApplicationDocument
        {
            DocumentType = type,
            OriginalFileName = saved.OriginalName,
            StoredFileName = saved.StoredName!,
            FileSize = saved.Size,
            UploadedAt = DateTime.UtcNow
        });
        return true;
    }

    [Authorize(Roles = RoleNames.Student)]
    public async Task<IActionResult> Details(int id)
    {
        var app = await _db.Applications
            .Include(a => a.Program)
            .Include(a => a.Documents)
            .Include(a => a.Comments).ThenInclude(c => c.User)
            .FirstOrDefaultAsync(a => a.ApplicationId == id && a.UserId == CurrentUserId);
        if (app == null) return NotFound();
        if (app.Status == AppStatus.Draft) return RedirectToAction(nameof(Form), new { id });
        return View(app);
    }

    [Authorize(Roles = RoleNames.Student), HttpPost]
    public async Task<IActionResult> ReplaceDocument(int id, string type, IFormFile? file)
    {
        var app = await _db.Applications.Include(a => a.Documents)
            .FirstOrDefaultAsync(a => a.ApplicationId == id && a.UserId == CurrentUserId);
        if (app == null) return NotFound();
        if (!IsEditable(app)) { FlashError("Documents can only be changed on a draft or when revision is requested."); return RedirectToAction(nameof(Details), new { id }); }
        if (!DocTypes.Required.Contains(type)) return BadRequest();

        var error = await _files.ValidateAsync(file);
        if (error != null) { FlashError(error); return RedirectToAction(nameof(Details), new { id }); }

        if (!await AttachAsync(app, type, file!)) { FlashError("The file could not be stored."); return RedirectToAction(nameof(Details), new { id }); }

        app.RequirementStatus = RequirementRules.Compute(app.Documents);
        app.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        Flash($"{type} uploaded. It will be verified again by an evaluator.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = RoleNames.Student), HttpPost]
    public async Task<IActionResult> RemoveDocument(int id, int documentId)
    {
        var app = await _db.Applications.Include(a => a.Documents)
            .FirstOrDefaultAsync(a => a.ApplicationId == id && a.UserId == CurrentUserId);
        if (app == null) return NotFound();
        if (app.Status != AppStatus.Draft) { FlashError("Documents can only be removed from a draft."); return RedirectToAction(nameof(Details), new { id }); }

        var doc = app.Documents.FirstOrDefault(d => d.DocumentId == documentId);
        if (doc != null) doc.IsDeleted = true;
        app.RequirementStatus = RequirementRules.Compute(app.Documents);
        await _db.SaveChangesAsync();
        Flash("Document removed.");
        return RedirectToAction(nameof(Form), new { id });
    }

    [Authorize(Roles = RoleNames.Student), HttpPost]
    public async Task<IActionResult> Comment(int id, string? message)
    {
        var app = await _db.Applications.Include(a => a.Program)
            .FirstOrDefaultAsync(a => a.ApplicationId == id && a.UserId == CurrentUserId);
        if (app == null) return NotFound();

        message = (message ?? "").Trim();
        if (message.Length == 0) { FlashError("Write a message first."); return RedirectToAction(nameof(Details), new { id }); }
        if (message.Length > 2000) message = message[..2000];

        _db.Comments.Add(new ApplicationComment { ApplicationId = id, UserId = CurrentUserId, Message = message });
        var user = await _db.Users.FirstAsync(u => u.Id == CurrentUserId);
        var text = $"{user.FullName} replied on application #{id}.";
        if (!string.IsNullOrEmpty(app.ReviewerId)) _notes.Add(app.ReviewerId, text, $"/Review/Case/{id}");
        else await _notes.AddForRoleAsync(RoleNames.Evaluator, text, $"/Review/Case/{id}");
        await _db.SaveChangesAsync();
        Flash("Comment sent.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = RoleNames.Student), HttpPost]
    public async Task<IActionResult> Resubmit(int id)
    {
        var app = await _db.Applications.Include(a => a.Program).Include(a => a.Documents)
            .FirstOrDefaultAsync(a => a.ApplicationId == id && a.UserId == CurrentUserId);
        if (app == null) return NotFound();
        if (app.Status != AppStatus.NeedsRevision) { FlashError("Only applications that need revision can be resubmitted."); return RedirectToAction(nameof(Details), new { id }); }

        var docs = app.Documents.Where(d => !d.IsDeleted).ToList();
        if (!DocTypes.Required.All(t => docs.Any(d => d.DocumentType == t)))
        {
            FlashError("Both required documents must be uploaded before you resubmit.");
            return RedirectToAction(nameof(Details), new { id });
        }

        var elig = EligibilityRules.Evaluate(app.Program!, app.Course, app.YearLevel, app.Gwa);
        app.IsEligible = elig.IsEligible;
        app.EligibilityNotes = elig.Notes;
        app.Status = AppStatus.Submitted;
        app.SubmittedAt = DateTime.UtcNow;
        app.UpdatedAt = DateTime.UtcNow;

        var user = await _db.Users.FirstAsync(u => u.Id == CurrentUserId);
        var text = $"{user.FullName} resubmitted application #{id}.";
        if (!string.IsNullOrEmpty(app.ReviewerId)) _notes.Add(app.ReviewerId, text, $"/Review/Case/{id}");
        else await _notes.AddForRoleAsync(RoleNames.Evaluator, text, $"/Review/Case/{id}");
        await _db.SaveChangesAsync();
        Flash("Application resubmitted for review.");
        return RedirectToAction(nameof(Details), new { id });
    }

    // =====================================================================
    //  ADMIN
    // =====================================================================

    [Authorize(Roles = RoleNames.Admin)]
    public async Task<IActionResult> All(string? status, int? programId, string? q, bool deleted = false, int page = 1)
    {
        IQueryable<ScholarApplication> baseQuery = deleted
            ? _db.Applications.IgnoreQueryFilters().Where(a => a.IsDeleted)
            : _db.Applications.Where(a => a.Status != AppStatus.Draft);

        var live = _db.Applications.Where(a => a.Status != AppStatus.Draft);
        var counts = await live.GroupBy(a => a.Status).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        int deletedCount = await _db.Applications.IgnoreQueryFilters().CountAsync(a => a.IsDeleted);

        var query = baseQuery;
        if (!deleted && !string.IsNullOrEmpty(status)) query = query.Where(a => a.Status == status);
        if (programId != null) query = query.Where(a => a.ProgramId == programId);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(a => a.User!.FullName.Contains(term) || a.StudentId.Contains(term) ||
                                     a.Program!.Name.Contains(term) || a.ApplicationId.ToString() == term);
        }

        var rows = await PagedList<AllAppRow>.CreateAsync(
            query.OrderByDescending(a => a.SubmittedAt ?? a.CreatedAt).Select(a => new AllAppRow
            {
                ApplicationId = a.ApplicationId,
                Name = a.User!.FullName,
                StudentId = a.StudentId,
                Program = a.Program!.Name,
                Gwa = a.Gwa,
                Status = a.Status,
                IsEligible = a.IsEligible,
                RubricScore = a.RubricScore,
                IsDeleted = a.IsDeleted
            }), page, 10);

        return View(new AllApplicationsVM
        {
            Rows = rows,
            Counts = counts,
            Total = counts.Values.Sum(),
            DeletedCount = deletedCount,
            Status = status,
            ShowDeleted = deleted,
            ProgramId = programId,
            Q = q,
            Programs = await _db.Programs.OrderBy(p => p.Name).ToListAsync()
        });
    }

    [Authorize(Roles = RoleNames.Admin), HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var app = await _db.Applications.Include(a => a.Disbursements).FirstOrDefaultAsync(a => a.ApplicationId == id);
        if (app == null) return NotFound();

        app.IsDeleted = true;
        var programIds = new HashSet<int>();
        foreach (var d in app.Disbursements.Where(d => !d.IsReleased))
        {
            d.IsDeleted = true;
            programIds.Add(d.ProgramId);
        }
        await _db.SaveChangesAsync();
        foreach (var pid in programIds) await _disb.RecalculateFundsAsync(pid);

        Flash($"Application #{id} was soft deleted. The record stays in the database and can be restored.");
        return RedirectToAction(nameof(All));
    }

    [Authorize(Roles = RoleNames.Admin), HttpPost]
    public async Task<IActionResult> Restore(int id)
    {
        var app = await _db.Applications.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.ApplicationId == id);
        if (app == null) return NotFound();
        app.IsDeleted = false;
        await _db.SaveChangesAsync();
        Flash($"Application #{id} was restored.");
        return RedirectToAction(nameof(All));
    }
}
