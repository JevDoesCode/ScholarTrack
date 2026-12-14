using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;
using ScholarTrack.Services;

namespace ScholarTrack.Controllers;

[Authorize(Roles = RoleNames.Evaluator + "," + RoleNames.Admin)]
public class GradeVerificationController : AppController
{
    private readonly AppDbContext _db;
    private readonly NotificationService _notes;
    private readonly DisbursementService _disb;

    public GradeVerificationController(AppDbContext db, NotificationService notes, DisbursementService disb)
    {
        _db = db;
        _notes = notes;
        _disb = disb;
    }

    public async Task<IActionResult> Index(int? id)
    {
        var pending = await _db.TermRecords
            .Include(t => t.Grades)
            .Include(t => t.Application).ThenInclude(a => a!.User)
            .Include(t => t.Application).ThenInclude(a => a!.Program)
            .Where(t => !t.IsGradeVerified && t.Application!.Status == AppStatus.Approved)
            .OrderBy(t => t.UpdatedAt ?? t.CreatedAt)
            .ToListAsync();

        var selected = pending.FirstOrDefault(t => t.TermRecordId == id) ?? pending.FirstOrDefault();
        ViewBag.Selected = selected;
        return View(pending);
    }

    [HttpPost]
    public async Task<IActionResult> Verify(int id)
    {
        var rec = await _db.TermRecords
            .Include(t => t.Grades)
            .Include(t => t.Application).ThenInclude(a => a!.Program)
            .FirstOrDefaultAsync(t => t.TermRecordId == id);
        if (rec == null || rec.Application == null) return NotFound();

        if (string.IsNullOrEmpty(rec.ProofStoredName))
        {
            FlashError("The scholar has not uploaded a grade proof yet. Request one before verifying.");
            return RedirectToAction(nameof(Index), new { id });
        }

        var me = await _db.Users.FirstAsync(u => u.Id == CurrentUserId);
        var program = rec.Application.Program!;

        // Recompute from the encoded subjects so the stored GWA and standing are always consistent.
        rec.ComputedGwa = GwaCalculator.Compute(rec.Grades.Select(g => (g.GradeValue, g.Units)));
        rec.StandingStatus = GwaCalculator.StandingFor(rec.ComputedGwa, program);
        rec.IsGradeVerified = true;
        rec.ClearerCopyRequested = false;
        rec.VerifiedBy = me.FullName;
        rec.VerifiedAt = DateTime.UtcNow;

        _notes.Add(rec.Application.UserId,
            $"Your {rec.AcademicTerm} grades were verified. Standing: {rec.StandingStatus}.", "/Gwa");
        await _db.SaveChangesAsync();
        await _disb.ReevaluateAsync(rec.ApplicationId);

        Flash($"Grades verified. GWA {Helpers.Fmt.Gwa(rec.ComputedGwa)} · {rec.StandingStatus}.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> RequestCopy(int id)
    {
        var rec = await _db.TermRecords.Include(t => t.Application).FirstOrDefaultAsync(t => t.TermRecordId == id);
        if (rec == null || rec.Application == null) return NotFound();

        rec.ClearerCopyRequested = true;
        _notes.Add(rec.Application.UserId, $"Please upload a clearer copy of your {rec.AcademicTerm} grade proof.", "/Gwa");
        await _db.SaveChangesAsync();
        Flash("The scholar was asked for a clearer copy.");
        return RedirectToAction(nameof(Index), new { id });
    }
}
