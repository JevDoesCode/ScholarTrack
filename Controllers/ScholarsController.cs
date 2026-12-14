using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Helpers;
using ScholarTrack.Models;
using ScholarTrack.Services;
using ScholarTrack.ViewModels;

namespace ScholarTrack.Controllers;

[Authorize(Roles = RoleNames.Admin)]
public class ScholarsController : AppController
{
    private readonly AppDbContext _db;
    private readonly DisbursementService _disb;

    public ScholarsController(AppDbContext db, DisbursementService disb)
    {
        _db = db;
        _disb = disb;
    }

    private IQueryable<ScholarRow> BuildRows(bool deleted)
    {
        var apps = deleted
            ? _db.Applications.IgnoreQueryFilters().Where(a => a.IsDeleted && a.Status == AppStatus.Approved)
            : _db.Applications.Where(a => a.Status == AppStatus.Approved);

        return apps.Select(a => new ScholarRow
        {
            ApplicationId = a.ApplicationId,
            Name = a.User!.FullName,
            StudentId = a.StudentId,
            Program = a.Program!.Name,
            ProgramId = a.ProgramId,
            Year = a.YearLevel,
            Gwa = _db.TermRecords.Where(t => t.ApplicationId == a.ApplicationId)
                .OrderByDescending(t => t.TermRecordId).Select(t => (decimal?)t.ComputedGwa).FirstOrDefault(),
            Standing = _db.TermRecords.Where(t => t.ApplicationId == a.ApplicationId)
                .OrderByDescending(t => t.TermRecordId).Select(t => t.StandingStatus).FirstOrDefault(),
            Stipend = _db.Disbursements.Where(d => d.ApplicationId == a.ApplicationId)
                .OrderByDescending(d => d.DisbursementId).Select(d => d.PaymentStatus).FirstOrDefault(),
            IsDeleted = a.IsDeleted
        });
    }

    public async Task<IActionResult> Index(string? standing, int? programId, string? q, string sort = "name", bool deleted = false, int page = 1)
    {
        var all = BuildRows(false);
        var term = AcademicTerms.Current();

        var filtered = BuildRows(deleted);
        if (!deleted)
        {
            if (standing == "none") filtered = filtered.Where(r => r.Standing == null);
            else if (!string.IsNullOrEmpty(standing) && Standings.All.Contains(standing)) filtered = filtered.Where(r => r.Standing == standing);
        }
        if (programId != null) filtered = filtered.Where(r => r.ProgramId == programId);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            filtered = filtered.Where(r => r.Name.Contains(s) || r.StudentId.Contains(s) || r.Program.Contains(s));
        }

        filtered = sort switch
        {
            "namedesc" => filtered.OrderByDescending(r => r.Name),
            "gwa" => filtered.OrderBy(r => r.Gwa == null).ThenBy(r => r.Gwa),
            "gwadesc" => filtered.OrderBy(r => r.Gwa == null).ThenByDescending(r => r.Gwa),
            _ => filtered.OrderBy(r => r.Name)
        };

        var rows = await PagedList<ScholarRow>.CreateAsync(filtered, page, 10);

        return View(new ScholarsVM
        {
            Rows = rows,
            Total = await all.CountAsync(),
            Good = await all.CountAsync(r => r.Standing == Standings.Good),
            Warning = await all.CountAsync(r => r.Standing == Standings.Warning),
            Probation = await all.CountAsync(r => r.Standing == Standings.Probation),
            Terminated = await all.CountAsync(r => r.Standing == Standings.Terminated),
            NoGrades = await all.CountAsync(r => r.Standing == null),
            OnHold = await _db.Disbursements.CountAsync(d => d.PaymentStatus == PayStatus.OnHold && d.Application!.Status == AppStatus.Approved),
            ReleasedThisTerm = await _db.Disbursements.CountAsync(d => d.Term == term &&
                (d.PaymentStatus == PayStatus.Released || d.PaymentStatus == PayStatus.Claimed)),
            CurrentTerm = term,
            Standing = standing,
            ProgramId = programId,
            Q = q,
            Sort = sort,
            ShowDeleted = deleted,
            DeletedCount = await _db.Applications.IgnoreQueryFilters().CountAsync(a => a.IsDeleted && a.Status == AppStatus.Approved),
            Programs = await _db.Programs.OrderBy(p => p.Name).ToListAsync()
        });
    }

    private async Task<ScholarDetailVM?> BuildDetailAsync(int id, ScholarEditVM? edit = null)
    {
        var app = await _db.Applications.IgnoreQueryFilters()
            .Include(a => a.User)
            .Include(a => a.Program)
            .FirstOrDefaultAsync(a => a.ApplicationId == id && a.Status == AppStatus.Approved);
        if (app == null) return null;

        var terms = await _db.TermRecords.Include(t => t.Grades)
            .Where(t => t.ApplicationId == id).OrderByDescending(t => t.TermRecordId).ToListAsync();
        var stipends = await _db.Disbursements.Where(d => d.ApplicationId == id)
            .OrderByDescending(d => d.DisbursementId).ToListAsync();

        decimal? cumulative = terms.Count == 0
            ? null
            : GwaCalculator.Compute(terms.SelectMany(t => t.Grades).Select(g => (g.GradeValue, g.Units)));

        return new ScholarDetailVM
        {
            App = app,
            Terms = terms,
            Stipends = stipends,
            Cumulative = cumulative,
            Programs = await _db.Programs.OrderBy(p => p.Name).ToListAsync(),
            Edit = edit ?? new ScholarEditVM
            {
                ApplicationId = app.ApplicationId,
                Course = app.Course,
                YearLevel = app.YearLevel,
                ProgramId = app.ProgramId
            }
        };
    }

    public async Task<IActionResult> Details(int id)
    {
        var vm = await BuildDetailAsync(id);
        return vm == null ? NotFound() : View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> Edit([Bind(Prefix = "Edit")] ScholarEditVM vm)
    {
        var app = await _db.Applications.Include(a => a.Disbursements).FirstOrDefaultAsync(a => a.ApplicationId == vm.ApplicationId && a.Status == AppStatus.Approved);
        if (app == null) return NotFound();

        var program = await _db.Programs.FirstOrDefaultAsync(p => p.ProgramId == vm.ProgramId);
        if (program == null) ModelState.AddModelError("Edit.ProgramId", "Choose a program.");
        if (program != null && vm.ProgramId != app.ProgramId && app.Disbursements.Count > 0)
            ModelState.AddModelError("Edit.ProgramId", "The program cannot change after stipends were scheduled.");

        if (!ModelState.IsValid)
        {
            var back = await BuildDetailAsync(vm.ApplicationId, vm);
            return View("Details", back);
        }

        app.Course = vm.Course.Trim();
        app.YearLevel = vm.YearLevel;
        app.ProgramId = vm.ProgramId;
        var elig = EligibilityRules.Evaluate(program!, app.Course, app.YearLevel, app.Gwa);
        app.IsEligible = elig.IsEligible;
        app.EligibilityNotes = elig.Notes;
        app.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        Flash("Scholar record updated.");
        return RedirectToAction(nameof(Details), new { id = vm.ApplicationId });
    }

    [HttpPost]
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

        Flash("Scholar soft deleted. The record stays in the database and can be restored.");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Opening this URL (GET) just shows the scholar; releasing is a POST. Admin only (403 for other roles).</summary>
    [HttpGet]
    public IActionResult ReleaseAllowance(int id) => RedirectToAction(nameof(Details), new { id });

    /// <summary>Releases the scholar's next scheduled stipend. The service blocks it unless documents, grades and standing are verified.</summary>
    [HttpPost]
    public async Task<IActionResult> ReleaseAllowance(int id, bool confirm = true)
    {
        var next = await _db.Disbursements
            .Where(d => d.ApplicationId == id && (d.PaymentStatus == PayStatus.Pending || d.PaymentStatus == PayStatus.OnHold))
            .OrderBy(d => d.DisbursementId).FirstOrDefaultAsync();
        if (next == null)
        {
            FlashError("There is no scheduled stipend to release for this scholar.");
            return RedirectToAction(nameof(Details), new { id });
        }
        var result = await _disb.ReleaseAsync(next.DisbursementId);
        if (result.Ok) Flash(result.Message); else FlashError(result.Message);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Restore(int id)
    {
        var app = await _db.Applications.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.ApplicationId == id);
        if (app == null) return NotFound();
        app.IsDeleted = false;
        await _db.SaveChangesAsync();
        Flash("Scholar restored.");
        return RedirectToAction(nameof(Details), new { id });
    }
}
