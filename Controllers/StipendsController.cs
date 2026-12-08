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
public class StipendsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IWebHostEnvironment _env;
    private readonly StipendService _stipends;
    private readonly NotificationService _notify;

    public StipendsController(ApplicationDbContext db, UserManager<ApplicationUser> users, IWebHostEnvironment env,
        StipendService stipends, NotificationService notify)
    {
        _db = db;
        _users = users;
        _env = env;
        _stipends = stipends;
        _notify = notify;
    }

    // ---------- Admin: stipend hub ----------
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Index()
    {
        await _stipends.RefreshAsync();
        var model = new StipendHubViewModel
        {
            Term = ScholarOptions.CurrentTerm,
            Items = await _db.Disbursements.AsNoTracking()
                .Include(d => d.Program).Include(d => d.Application).ThenInclude(a => a!.User)
                .Where(d => d.Term == ScholarOptions.CurrentTerm).OrderBy(d => d.DisbursementId).ToListAsync(),
            Programs = await _db.Programs.AsNoTracking().OrderBy(p => p.Name).ToListAsync()
        };
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Generate()
    {
        var approved = await _db.Applications.Include(a => a.Program).Include(a => a.Disbursements)
            .Where(a => a.Status == ApplicationStatus.Approved).ToListAsync();

        var created = 0;
        foreach (var app in approved)
        {
            if (app.Program == null || app.Program.StipendAmount <= 0) continue;
            if (app.Disbursements.Any(d => d.Term == ScholarOptions.CurrentTerm)) continue;

            _db.Disbursements.Add(new Disbursement
            {
                ApplicationId = app.ApplicationId,
                ProgramId = app.ProgramId,
                Term = ScholarOptions.CurrentTerm,
                Amount = app.Program.StipendAmount,
                ScheduledDate = DateTime.Today.AddDays(14)
            });
            app.Program.AllocatedAmount += app.Program.StipendAmount;
            created++;
        }
        await _db.SaveChangesAsync();
        await _stipends.RefreshAsync();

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

        if (d.PaymentStatus != PaymentStatus.Pending && d.PaymentStatus != PaymentStatus.OnHold)
        {
            TempData["Error"] = "This stipend was already released or returned.";
            return RedirectToAction(nameof(Index));
        }

        // The server re-checks compliance, so a locked button cannot be bypassed.
        var grades = await _db.TermGrades.Where(g => g.ApplicationId == d.ApplicationId && g.AcademicTerm == d.Term).ToListAsync();
        var reasons = ComplianceService.HoldReasons(d.Application!, d.Program!, grades);
        if (reasons.Count > 0)
        {
            d.PaymentStatus = PaymentStatus.OnHold;
            d.HoldReason = string.Join("; ", reasons);
            await _db.SaveChangesAsync();
            TempData["Error"] = $"Cannot release: {d.HoldReason}.";
            return RedirectToAction(nameof(Index));
        }

        if (d.Program!.DisbursedAmount + d.Amount > d.Program.TotalBudget)
        {
            TempData["Error"] = $"Not enough budget left in {d.Program.Name}.";
            return RedirectToAction(nameof(Index));
        }

        d.PaymentStatus = PaymentStatus.Released;
        d.HoldReason = string.Empty;
        d.Program.DisbursedAmount += d.Amount;
        _notify.Add(d.Application!.UserId, $"Your stipend of {d.Amount:N2} was released. Please upload your signed receipt.");
        await _db.SaveChangesAsync();

        TempData["Message"] = $"Released {d.Amount:N2}. {d.Program.Name} has {d.Program.RemainingBudget:N2} remaining.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Return(int id)
    {
        var d = await _db.Disbursements.Include(x => x.Program).FirstOrDefaultAsync(x => x.DisbursementId == id);
        if (d == null) return NotFound();

        if (d.PaymentStatus != PaymentStatus.Released && d.PaymentStatus != PaymentStatus.Claimed)
        {
            TempData["Error"] = "Only released stipends can be returned.";
            return RedirectToAction(nameof(Index));
        }
        if (d.BillingId != null)
        {
            TempData["Error"] = "This stipend is already on a billing statement.";
            return RedirectToAction(nameof(Index));
        }

        d.PaymentStatus = PaymentStatus.Returned;
        d.Program!.DisbursedAmount -= d.Amount;
        d.Program.AllocatedAmount -= d.Amount;
        await _db.SaveChangesAsync();
        TempData["Message"] = "Stipend marked as returned and the funds were added back to the budget.";
        return RedirectToAction(nameof(Index));
    }

    // Soft delete, only before the stipend is released.
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Remove(int id)
    {
        var d = await _db.Disbursements.Include(x => x.Program).FirstOrDefaultAsync(x => x.DisbursementId == id);
        if (d == null) return NotFound();

        if (d.PaymentStatus != PaymentStatus.Pending && d.PaymentStatus != PaymentStatus.OnHold)
        {
            TempData["Error"] = "Only stipends that are not released yet can be removed.";
            return RedirectToAction(nameof(Index));
        }

        d.IsDeleted = true;
        d.Program!.AllocatedAmount -= d.Amount;
        await _db.SaveChangesAsync();
        TempData["Message"] = "Stipend removed.";
        return RedirectToAction(nameof(Index));
    }

    // ---------- Student: my stipends ----------
    [Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Mine()
    {
        await _stipends.RefreshAsync();
        var userId = _users.GetUserId(User);
        var items = await _db.Disbursements.AsNoTracking().Include(d => d.Program)
            .Where(d => d.Application!.UserId == userId).OrderByDescending(d => d.DisbursementId).ToListAsync();
        return View(items);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> UploadReceipt(int id, IFormFile? file)
    {
        var userId = _users.GetUserId(User);
        var d = await _db.Disbursements.FirstOrDefaultAsync(x => x.DisbursementId == id && x.Application!.UserId == userId);
        if (d == null) return NotFound();

        if (d.PaymentStatus != PaymentStatus.Released)
        {
            TempData["Error"] = "You can upload a receipt once the stipend is released.";
            return RedirectToAction(nameof(Mine));
        }

        var (error, stored, _) = await FileStorage.SaveAsync(file, _env.ContentRootPath);
        if (error != null)
        {
            TempData["Error"] = error;
            return RedirectToAction(nameof(Mine));
        }

        d.AckFilePath = stored;
        d.PaymentStatus = PaymentStatus.Claimed;
        await _db.SaveChangesAsync();
        TempData["Message"] = "Receipt uploaded. The stipend is now marked as claimed.";
        return RedirectToAction(nameof(Mine));
    }
}
