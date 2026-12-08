using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;
using ScholarTrack.ViewModels;

namespace ScholarTrack.Controllers;

// Admin only: eligibility rules, standing cut-offs, stipend amount and budget for each program.
[Authorize(Roles = AppRoles.Admin)]
public class ProgramsController : Controller
{
    private readonly ApplicationDbContext _db;

    public ProgramsController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        return View(await _db.Programs.AsNoTracking().OrderBy(p => p.Name).ToListAsync());
    }

    public async Task<IActionResult> Edit(int id)
    {
        var p = await _db.Programs.AsNoTracking().FirstOrDefaultAsync(x => x.ProgramId == id);
        if (p == null) return NotFound();

        return View(new ProgramInputModel
        {
            ProgramId = p.ProgramId, Name = p.Name, MaxGwa = p.MaxGwa,
            AllowedCourses = p.AllowedCourses, AllowedYearLevels = p.AllowedYearLevels,
            GoodMaxGwa = p.GoodMaxGwa, WarningMaxGwa = p.WarningMaxGwa, ProbationMaxGwa = p.ProbationMaxGwa,
            StipendAmount = p.StipendAmount, TotalBudget = p.TotalBudget
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ProgramInputModel input)
    {
        var program = await _db.Programs.FirstOrDefaultAsync(p => p.ProgramId == id);
        if (program == null) return NotFound();

        var years = (input.AllowedYearLevels ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (years.Any(y => !int.TryParse(y, out var n) || n < 1 || n > 5))
        {
            ModelState.AddModelError(nameof(input.AllowedYearLevels), "Use whole numbers from 1 to 5, separated by commas.");
        }
        if (!(input.GoodMaxGwa < input.WarningMaxGwa && input.WarningMaxGwa < input.ProbationMaxGwa))
        {
            ModelState.AddModelError(nameof(input.GoodMaxGwa), "Cut-offs must increase: Good, then Warning, then Probation.");
        }
        if (input.TotalBudget < program.DisbursedAmount)
        {
            ModelState.AddModelError(nameof(input.TotalBudget), "The budget cannot be lower than the amount already disbursed.");
        }
        if (!ModelState.IsValid)
        {
            input.ProgramId = id;
            return View(input);
        }

        program.Name = input.Name.Trim();
        program.MaxGwa = input.MaxGwa;
        program.AllowedCourses = (input.AllowedCourses ?? string.Empty).Trim();
        program.AllowedYearLevels = string.Join(",", years);
        program.GoodMaxGwa = input.GoodMaxGwa;
        program.WarningMaxGwa = input.WarningMaxGwa;
        program.ProbationMaxGwa = input.ProbationMaxGwa;
        program.StipendAmount = input.StipendAmount;
        program.TotalBudget = input.TotalBudget;
        await _db.SaveChangesAsync();

        TempData["Message"] = $"{program.Name} was updated.";
        return RedirectToAction(nameof(Index));
    }
}
