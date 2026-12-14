using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;
using ScholarTrack.Services;
using ScholarTrack.ViewModels;

namespace ScholarTrack.Controllers;

/// <summary>GWA calculator for approved scholars (UC-02). Standing is computed from the program cut-offs.</summary>
[Authorize(Roles = RoleNames.Student)]
public class GwaController : AppController
{
    private readonly AppDbContext _db;
    private readonly FileStorageService _files;
    private readonly NotificationService _notes;
    private readonly DisbursementService _disb;

    public GwaController(AppDbContext db, FileStorageService files, NotificationService notes, DisbursementService disb)
    {
        _db = db;
        _files = files;
        _notes = notes;
        _disb = disb;
    }

    private async Task<GwaVM> BuildAsync(int? appId, string? term, List<SubjectRow>? rows)
    {
        var apps = await _db.Applications.Include(a => a.Program)
            .Where(a => a.UserId == CurrentUserId && a.Status == AppStatus.Approved)
            .OrderBy(a => a.ApplicationId).ToListAsync();

        var vm = new GwaVM { ApprovedApps = apps, TermOptions = AcademicTerms.Options() };
        var app = apps.FirstOrDefault(a => a.ApplicationId == appId) ?? apps.FirstOrDefault();
        if (app == null) return vm;

        vm.App = app;
        vm.ApplicationId = app.ApplicationId;
        vm.Term = string.IsNullOrWhiteSpace(term) ? AcademicTerms.Current() : term.Trim();
        if (!vm.TermOptions.Contains(vm.Term)) vm.TermOptions.Insert(0, vm.Term);

        vm.History = await _db.TermRecords.Include(t => t.Grades)
            .Where(t => t.ApplicationId == app.ApplicationId).OrderBy(t => t.TermRecordId).ToListAsync();
        vm.Record = vm.History.FirstOrDefault(t => string.Equals(t.AcademicTerm, vm.Term, StringComparison.OrdinalIgnoreCase));
        vm.TermNumber = vm.Record != null ? vm.History.IndexOf(vm.Record) + 1 : vm.History.Count + 1;
        vm.Cumulative = vm.History.Count == 0
            ? null
            : GwaCalculator.Compute(vm.History.SelectMany(t => t.Grades).Select(g => (g.GradeValue, g.Units)));

        if (rows != null) vm.Rows = rows;
        else if (vm.Record != null)
            vm.Rows = vm.Record.Grades.OrderBy(g => g.GradeId)
                .Select(g => new SubjectRow { SubjectCode = g.SubjectCode, Units = g.Units, Grade = g.GradeValue }).ToList();
        else
            vm.Rows = new List<SubjectRow> { new(), new(), new() };

        var valid = vm.Rows.Where(r => r.Grade != null && r.Units > 0 && r.Grade >= 1 && r.Grade <= 5)
            .Select(r => (r.Grade!.Value, r.Units)).ToList();
        vm.Units = valid.Sum(v => v.Units);
        vm.Gwa = GwaCalculator.Compute(valid);
        vm.StandingName = valid.Count == 0 ? "" : GwaCalculator.StandingFor(vm.Gwa, app.Program!);
        return vm;
    }

    public async Task<IActionResult> Index(int? appId, string? term)
        => View(await BuildAsync(appId, term, null));

    [HttpPost]
    public async Task<IActionResult> Save(GwaVM vm, IFormFile? proof)
    {
        var app = await _db.Applications.Include(a => a.Program)
            .FirstOrDefaultAsync(a => a.ApplicationId == vm.ApplicationId && a.UserId == CurrentUserId && a.Status == AppStatus.Approved);
        if (app == null) return NotFound();

        var term = (vm.Term ?? "").Trim();
        var rows = (vm.Rows ?? new List<SubjectRow>())
            .Where(r => !string.IsNullOrWhiteSpace(r.SubjectCode) || r.Grade != null).ToList();

        if (term.Length == 0 || term.Length > 50) ModelState.AddModelError(nameof(vm.Term), "Choose the academic term.");
        if (rows.Count == 0) ModelState.AddModelError("", "Add at least one subject with its grade.");
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            if (string.IsNullOrWhiteSpace(r.SubjectCode)) ModelState.AddModelError("", $"Row {i + 1}: enter the subject code.");
            if (r.Units < 1 || r.Units > 12) ModelState.AddModelError("", $"Row {i + 1}: units must be between 1 and 12.");
            if (r.Grade == null || r.Grade < 1.00m || r.Grade > 5.00m) ModelState.AddModelError("", $"Row {i + 1}: the grade must be between 1.00 and 5.00.");
        }

        var existing = await _db.TermRecords.Include(t => t.Grades)
            .FirstOrDefaultAsync(t => t.ApplicationId == app.ApplicationId && t.AcademicTerm == term);
        if (existing is { IsGradeVerified: true })
            ModelState.AddModelError("", "This term was already verified by an evaluator and is locked.");

        string? proofError = null;
        if (proof != null && proof.Length > 0)
        {
            proofError = await _files.ValidateAsync(proof);
            if (proofError != null) ModelState.AddModelError("proof", proofError);
        }

        if (!ModelState.IsValid)
        {
            var back = await BuildAsync(vm.ApplicationId, term, rows.Count == 0 ? null : rows);
            return View("Index", back);
        }

        var now = DateTime.UtcNow;
        var records = existing;
        if (records == null)
        {
            records = new TermRecord { ApplicationId = app.ApplicationId, AcademicTerm = term, CreatedAt = now };
            _db.TermRecords.Add(records);
        }
        else
        {
            foreach (var g in records.Grades) g.IsDeleted = true;
        }

        foreach (var r in rows)
        {
            records.Grades.Add(new TermGrade
            {
                SubjectCode = r.SubjectCode!.Trim(),
                Units = r.Units,
                GradeValue = r.Grade!.Value
            });
        }

        records.TotalUnits = rows.Sum(r => r.Units);
        records.ComputedGwa = GwaCalculator.Compute(rows.Select(r => (r.Grade!.Value, r.Units)));
        records.StandingStatus = GwaCalculator.StandingFor(records.ComputedGwa, app.Program!);
        records.IsGradeVerified = false;
        records.VerifiedBy = null;
        records.VerifiedAt = null;
        records.UpdatedAt = now;

        if (proof != null && proof.Length > 0)
        {
            var saved = await _files.SaveAsync(proof);
            if (!saved.Ok)
            {
                FlashError(saved.Error ?? "The proof could not be stored.");
                return RedirectToAction(nameof(Index), new { appId = app.ApplicationId, term });
            }
            records.ProofStoredName = saved.StoredName;
            records.ProofOriginalName = saved.OriginalName;
            records.ClearerCopyRequested = false;
        }

        var user = await _db.Users.FirstAsync(u => u.Id == CurrentUserId);
        await _notes.AddForRoleAsync(RoleNames.Evaluator,
            $"{user.FullName} encoded {term} grades for verification.", "/GradeVerification");
        await _db.SaveChangesAsync();
        await _disb.ReevaluateAsync(app.ApplicationId);

        Flash($"Saved. {term}: GWA {Helpers.Fmt.Gwa(records.ComputedGwa)} · {records.StandingStatus}. An evaluator will verify it against your proof.");
        return RedirectToAction(nameof(Index), new { appId = app.ApplicationId, term });
    }
}
