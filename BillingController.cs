using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;
using ScholarTrack.ViewModels;

namespace ScholarTrack.Controllers;

// Admin only: bill each program's sponsor for the stipends that were released.
[Authorize(Roles = AppRoles.Admin)]
public class BillingController : Controller
{
    private readonly ApplicationDbContext _db;

    public BillingController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var programs = await _db.Programs.AsNoTracking().OrderBy(p => p.Name).ToListAsync();
        var unbilled = await _db.Disbursements.AsNoTracking()
            .Where(d => d.BillingId == null && (d.PaymentStatus == PaymentStatus.Released || d.PaymentStatus == PaymentStatus.Claimed))
            .GroupBy(d => new { d.ProgramId, d.Term })
            .Select(g => new UnbilledRow { ProgramId = g.Key.ProgramId, Term = g.Key.Term, Count = g.Count(), Total = g.Sum(x => x.Amount) })
            .ToListAsync();
        foreach (var row in unbilled) row.ProgramName = programs.FirstOrDefault(p => p.ProgramId == row.ProgramId)?.Name ?? string.Empty;

        var model = new BillingIndexViewModel
        {
            Programs = programs,
            Unbilled = unbilled,
            Statements = await _db.BillingStatements.AsNoTracking().Include(b => b.Program).OrderByDescending(b => b.BillingId).ToListAsync()
        };
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Generate(int programId, string? term)
    {
        term = term?.Trim();
        if (string.IsNullOrEmpty(term) || term.Length > 30 || !await _db.Programs.AnyAsync(p => p.ProgramId == programId))
        {
            TempData["Error"] = "Choose a program and enter a term.";
            return RedirectToAction(nameof(Index));
        }

        // Only released stipends that are not on another statement are billed, so nothing is billed twice.
        var items = await _db.Disbursements
            .Where(d => d.ProgramId == programId && d.Term == term && d.BillingId == null
                        && (d.PaymentStatus == PaymentStatus.Released || d.PaymentStatus == PaymentStatus.Claimed))
            .ToListAsync();
        if (items.Count == 0)
        {
            TempData["Error"] = "There are no unbilled released stipends for that program and term.";
            return RedirectToAction(nameof(Index));
        }

        var statement = new BillingStatement
        {
            ProgramId = programId,
            Term = term,
            TotalAmount = items.Sum(i => i.Amount),
            Status = BillingStatus.Unpaid,
            BilledDate = DateTime.UtcNow,
            Disbursements = items
        };
        _db.BillingStatements.Add(statement);
        await _db.SaveChangesAsync();

        TempData["Message"] = $"Statement #{statement.BillingId} created for {items.Count} stipend(s), total {statement.TotalAmount:N2}.";
        return RedirectToAction(nameof(Details), new { id = statement.BillingId });
    }

    public async Task<IActionResult> Details(int id)
    {
        var statement = await _db.BillingStatements.AsNoTracking().Include(b => b.Program)
            .Include(b => b.Disbursements).ThenInclude(d => d.Application).ThenInclude(a => a!.User)
            .FirstOrDefaultAsync(b => b.BillingId == id);
        return statement == null ? NotFound() : View(statement);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkPaid(int id)
    {
        var statement = await _db.BillingStatements.FirstOrDefaultAsync(b => b.BillingId == id);
        if (statement == null) return NotFound();

        if (statement.Status == BillingStatus.Paid)
        {
            TempData["Error"] = "This statement is already paid and locked.";
            return RedirectToAction(nameof(Details), new { id });
        }

        statement.Status = BillingStatus.Paid;
        statement.PaidDate = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        TempData["Message"] = "Statement marked as paid.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // Soft delete an unpaid statement; its stipends become billable again.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int id)
    {
        var statement = await _db.BillingStatements.Include(b => b.Disbursements).FirstOrDefaultAsync(b => b.BillingId == id);
        if (statement == null) return NotFound();

        if (statement.Status == BillingStatus.Paid)
        {
            TempData["Error"] = "Paid statements are locked and cannot be removed.";
            return RedirectToAction(nameof(Details), new { id });
        }

        foreach (var d in statement.Disbursements) d.BillingId = null;
        statement.IsDeleted = true;
        await _db.SaveChangesAsync();
        TempData["Message"] = "Statement removed.";
        return RedirectToAction(nameof(Index));
    }
}
