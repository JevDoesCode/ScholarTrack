using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;
using ScholarTrack.ViewModels;

namespace ScholarTrack.Controllers;

// Admin only: configure the eligibility rules for each scholarship program.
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
        var program = await _db.Programs.AsNoTracking().FirstOrDefaultAsync(p => p.ProgramId == id);
        if (program == null) return NotFound();

        return View(new ProgramInputModel
        {
            ProgramId = program.ProgramId,
            Name = program.Name,
            MaxGwa = program.MaxGwa,
            AllowedCourses = program.AllowedCourses,
            AllowedYearLevels = program.AllowedYearLevels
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
        if (!ModelState.IsValid)
        {
            input.ProgramId = id;
            return View(input);
        }

        program.Name = input.Name.Trim();
        program.MaxGwa = input.MaxGwa;
        program.AllowedCourses = (input.AllowedCourses ?? string.Empty).Trim();
        program.AllowedYearLevels = string.Join(",", years);
        await _db.SaveChangesAsync();

        TempData["Message"] = $"{program.Name} was updated.";
        return RedirectToAction(nameof(Index));
    }
}
