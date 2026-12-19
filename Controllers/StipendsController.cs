using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;
using ScholarTrack.Services;

namespace ScholarTrack.Controllers;

[Authorize]
public class StipendsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;

    public StipendsController(ApplicationDbContext db, UserManager<ApplicationUser> users)
    {
        _db = db;
        _users = users;
    }

    // Re-check compliance for every unreleased stipend so the hold reasons are always current.
    private async Task RefreshAsync()
    {
        var items = await _db.Disbursements.Include(d => d.Program).Include(d => d.Application).ThenInclude(a => a!.Documents)
            .Where(d => d.Term == ScholarOptions.CurrentTerm && d.Status != PaymentStatus.Released).ToListAsync();
        var appIds = items.Select(i => i.ApplicationId).ToList();
        var grades = await _db.TermGrades.Where(g => appIds.Contains(g.ApplicationId) && g.Term == ScholarOptions.CurrentTerm).ToListAsync();

        foreach (var d in items)
        {
            var reasons = ComplianceService.HoldReasons(d.Application!, d.Program!, grades.Where(g => g.ApplicationId == d.ApplicationId).ToList());
            d.Status = reasons.Count > 0 ? PaymentStatus.OnHold : PaymentStatus.Pending;
            d.HoldReason = string.Join("; ", reasons);
        }
        await _db.SaveChangesAsync();
    }

    // ---------- Admin: stipend hub ----------
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Index()
    {
        await RefreshAsync();
        ViewBag.Programs = await _db.Programs.AsNoTracking().OrderBy(p => p.Name).ToListAsync();
        var items = await _db.Disbursements.AsNoTracking()
            .Include(d => d.Program).Include(d => d.Application).ThenInclude(a => a!.User)
            .Where(d => d.Term == ScholarOptions.CurrentTerm).OrderBy(d => d.DisbursementId).ToListAsync();
        return View(items);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Generate()
    {
        var approved = await _db.Applications.Include(a => a.Program).Include(a => a.Disbursements)
            .Where(a => a.Status == ApplicationStatus.Approved).ToListAsync();

        var created = 0;
        foreach (var app in approved)
        {
            if (app.Program!.StipendAmount <= 0) continue;
            if (app.Disbursements.Any(d => d.Term == ScholarOptions.CurrentTerm)) continue;
            _db.Disbursements.Add(new Disbursement
            {
                ApplicationId = app.ApplicationId, ProgramId = app.ProgramId,
                Term = ScholarOptions.CurrentTerm, Amount = app.Program.StipendAmount
            });
            created++;
        }
        await _db.SaveChangesAsync();

        TempData["Message"] = created == 0
            ? "Every approved scholar already has a stipend for this term."
            : $"Created {created} stipend(s) for {ScholarOptions.CurrentTerm}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Release(int id)
    {
        var d = await _db.Disbursements.Include(x => x.Program).Include(x => x.Application).ThenInclude(a => a!.Documents)
            .FirstOrDefaultAsync(x => x.DisbursementId == id);
        if (d == null) return NotFound();
        if (d.Status == PaymentStatus.Released)
        {
            TempData["Error"] = "This stipend was already released.";
            return RedirectToAction(nameof(Index));
        }

        // The server re-checks compliance, so a disabled button cannot be bypassed.
        var grades = await _db.TermGrades.Where(g => g.ApplicationId == d.ApplicationId && g.Term == d.Term).ToListAsync();
        var reasons = ComplianceService.HoldReasons(d.Application!, d.Program!, grades);
        if (reasons.Count > 0)
        {
            d.Status = PaymentStatus.OnHold;
            d.HoldReason = string.Join("; ", reasons);
            await _db.SaveChangesAsync();
            TempData["Error"] = $"Cannot release: {d.HoldReason}.";
            return RedirectToAction(nameof(Index));
        }
        if (d.Program!.RemainingBudget < d.Amount)
        {
            TempData["Error"] = $"Not enough budget left in {d.Program.Name}.";
            return RedirectToAction(nameof(Index));
        }

        d.Status = PaymentStatus.Released;
        d.HoldReason = string.Empty;
        d.Program.DisbursedAmount += d.Amount;
        await _db.SaveChangesAsync();
        TempData["Message"] = $"Released {d.Amount:N2}. {d.Program.Name} has {d.Program.RemainingBudget:N2} remaining.";
        return RedirectToAction(nameof(Index));
    }

    // ---------- Student: my stipends ----------
    [Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Mine()
    {
        await RefreshAsync();
        var userId = _users.GetUserId(User);
        var items = await _db.Disbursements.AsNoTracking().Include(d => d.Program)
            .Where(d => d.Application!.UserId == userId).OrderByDescending(d => d.DisbursementId).ToListAsync();
        return View(items);
    }
}
