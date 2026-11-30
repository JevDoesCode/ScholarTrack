using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;
using ScholarTrack.ViewModels;

namespace ScholarTrack.Controllers;

// The scholar registry: every student with an Approved application.
[Authorize(Roles = AppRoles.Staff)]
public class ScholarsController : Controller
{
    private const int PageSize = 10;
    private readonly ApplicationDbContext _db;

    public ScholarsController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index(string? search, int? programId, AllowanceStatus? allowance, string? sort, int page = 1)
    {
        search = search?.Trim();
        var sortKey = sort != null && ApplicationListViewModel.SortOptions.ContainsKey(sort) ? sort : "name";

        IQueryable<ScholarApplication> query = _db.Applications.AsNoTracking()
            .Include(a => a.Program).Include(a => a.User)
            .Where(a => a.Status == ApplicationStatus.Approved);

        var overall = await query.CountAsync();

        if (!string.IsNullOrEmpty(search))
        {
            query = int.TryParse(search, out var number)
                ? query.Where(a => a.User!.FullName.Contains(search) || a.StudentId.Contains(search) || a.ApplicationId == number)
                : query.Where(a => a.User!.FullName.Contains(search) || a.StudentId.Contains(search));
        }
        if (programId.HasValue) query = query.Where(a => a.ProgramId == programId.Value);
        if (allowance.HasValue) query = query.Where(a => a.Allowance == allowance.Value);

        query = sortKey switch
        {
            "name_desc" => query.OrderByDescending(a => a.User!.FullName),
            "year" => query.OrderBy(a => a.YearLevel).ThenBy(a => a.User!.FullName),
            "newest" => query.OrderByDescending(a => a.ApplicationId),
            _ => query.OrderBy(a => a.User!.FullName)
        };

        var total = await query.CountAsync();
        var pageCount = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, pageCount);

        var model = new ApplicationListViewModel
        {
            Items = await query.Skip((page - 1) * PageSize).Take(PageSize).ToListAsync(),
            Programs = await _db.Programs.AsNoTracking().OrderBy(p => p.Name).ToListAsync(),
            Search = search,
            ProgramId = programId,
            Allowance = allowance,
            Sort = sortKey,
            Page = page,
            PageSize = PageSize,
            PageCount = pageCount,
            TotalCount = total,
            OverallCount = overall
        };
        return View(model);
    }

    // Admin only. Students and evaluators get HTTP 403.
    [HttpGet, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> ReleaseAllowance(int id)
    {
        var scholar = await FindScholarAsync(id);
        return scholar == null ? NotFound() : View(scholar);
    }

    [HttpPost, ActionName("ReleaseAllowance"), ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> ReleaseAllowanceConfirmed(int id)
    {
        var scholar = await _db.Applications.FirstOrDefaultAsync(a => a.ApplicationId == id && a.Status == ApplicationStatus.Approved);
        if (scholar == null) return NotFound();

        scholar.Allowance = AllowanceStatus.Released;
        await _db.SaveChangesAsync();
        TempData["Message"] = "Allowance released.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> SetPending(int id, string? returnUrl)
    {
        var scholar = await _db.Applications.FirstOrDefaultAsync(a => a.ApplicationId == id && a.Status == ApplicationStatus.Approved);
        if (scholar == null) return NotFound();

        scholar.Allowance = AllowanceStatus.Pending;
        await _db.SaveChangesAsync();
        TempData["Message"] = "Allowance set back to Pending.";
        return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(nameof(Index));
    }

    // Soft delete: the record stays in the database but disappears from the registry.
    [HttpGet, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Delete(int id)
    {
        var scholar = await FindScholarAsync(id);
        return scholar == null ? NotFound() : View(scholar);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var scholar = await _db.Applications.FirstOrDefaultAsync(a => a.ApplicationId == id && a.Status == ApplicationStatus.Approved);
        if (scholar == null) return NotFound();

        scholar.IsDeleted = true;
        await _db.SaveChangesAsync();
        TempData["Message"] = "Scholar removed from the registry.";
        return RedirectToAction(nameof(Index));
    }

    private Task<ScholarApplication?> FindScholarAsync(int id) =>
        _db.Applications.AsNoTracking().Include(a => a.Program).Include(a => a.User)
            .FirstOrDefaultAsync(a => a.ApplicationId == id && a.Status == ApplicationStatus.Approved);
}
