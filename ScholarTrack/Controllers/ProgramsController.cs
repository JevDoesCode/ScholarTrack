using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;
using ScholarTrack.Services;
using ScholarTrack.ViewModels;

namespace ScholarTrack.Controllers;

[Authorize(Roles = RoleNames.Admin)]
public class ProgramsController : AppController
{
    private readonly AppDbContext _db;

    public ProgramsController(AppDbContext db) => _db = db;

    private async Task<ProgramsVM> BuildAsync(int? id, ProgramFormVM? form = null)
    {
        var programs = await _db.Programs.Include(p => p.Criteria).OrderBy(p => p.Name).ToListAsync();

        ProgramFormVM selected;
        if (form != null) selected = form;
        else if (id == 0) selected = new ProgramFormVM();
        else
        {
            var p = programs.FirstOrDefault(x => x.ProgramId == id) ?? programs.FirstOrDefault();
            selected = p == null ? new ProgramFormVM() : ProgramFormVM.From(p);
        }

        return new ProgramsVM { Programs = programs, Form = selected };
    }

    public async Task<IActionResult> Index(int? id) => View(await BuildAsync(id));

    [HttpPost]
    public async Task<IActionResult> Save([Bind(Prefix = "Form")] ProgramFormVM vm)
    {
        vm.Name = (vm.Name ?? "").Trim();
        vm.AllowedCourses = string.Join(", ", EligibilityRules.ParseCourses(vm.AllowedCourses));
        vm.Criteria = (vm.Criteria ?? new List<CriterionRow>())
            .Where(c => !string.IsNullOrWhiteSpace(c.Name) || c.Weight != null).ToList();

        ScholarshipProgram? program = null;
        if (vm.ProgramId != 0)
        {
            program = await _db.Programs.Include(p => p.Criteria).FirstOrDefaultAsync(p => p.ProgramId == vm.ProgramId);
            if (program == null) return NotFound();
            vm.AllocatedAmount = program.AllocatedAmount;
            vm.DisbursedAmount = program.DisbursedAmount;
        }

        if (vm.Name.Length > 0 && await _db.Programs.AnyAsync(p => p.ProgramId != vm.ProgramId && p.Name.ToLower() == vm.Name.ToLower()))
            ModelState.AddModelError("Form.Name", "A program with this name already exists.");

        if (vm.MaxGwa < 1m || vm.MaxGwa > 5m) ModelState.AddModelError("", "Maximum GWA must be between 1.00 and 5.00.");
        if (vm.MinYearLevel < 1 || vm.MaxYearLevel > 10 || vm.MinYearLevel > vm.MaxYearLevel)
            ModelState.AddModelError("", "Allowed year levels must be a valid range, for example 1 to 4.");
        if (vm.GoodMaxGwa < 1m || vm.ProbationMaxGwa > 5m || !(vm.GoodMaxGwa < vm.WarningMaxGwa && vm.WarningMaxGwa < vm.ProbationMaxGwa))
            ModelState.AddModelError("", "Standing cut-offs must increase: Good, then Warning, then Probation (between 1.00 and 5.00).");
        if (vm.TotalBudget < 0 || vm.DefaultStipend < 0) ModelState.AddModelError("", "Budget and stipend amounts cannot be negative.");
        if (vm.TotalBudget < vm.DisbursedAmount)
            ModelState.AddModelError("", $"Total budget cannot be lower than the amount already disbursed ({Helpers.Fmt.Peso(vm.DisbursedAmount)}).");

        for (int i = 0; i < vm.Criteria.Count; i++)
        {
            var c = vm.Criteria[i];
            if (string.IsNullOrWhiteSpace(c.Name)) ModelState.AddModelError("", $"Criterion {i + 1}: enter a name.");
            if (c.Weight == null || c.Weight < 0 || c.Weight > 100) ModelState.AddModelError("", $"Criterion {i + 1}: the weight must be between 0 and 100.");
        }
        if (vm.Criteria.Count > 0 && vm.Criteria.All(c => c.Weight != null) &&
            !RubricCalculator.WeightsValid(vm.Criteria.Select(c => c.Weight!.Value)))
            ModelState.AddModelError("", $"Rubric weights must total 100% (currently {vm.Criteria.Sum(c => c.Weight ?? 0):0.##}%).");

        if (!ModelState.IsValid) return View("Index", await BuildAsync(null, vm));

        if (program == null)
        {
            program = new ScholarshipProgram();
            _db.Programs.Add(program);
        }

        program.Name = vm.Name;
        program.MaxGwa = vm.MaxGwa;
        program.AllowedCourses = vm.AllowedCourses ?? "";
        program.MinYearLevel = vm.MinYearLevel;
        program.MaxYearLevel = vm.MaxYearLevel;
        program.GoodMaxGwa = vm.GoodMaxGwa;
        program.WarningMaxGwa = vm.WarningMaxGwa;
        program.ProbationMaxGwa = vm.ProbationMaxGwa;
        program.DefaultStipend = vm.DefaultStipend;
        program.TotalBudget = vm.TotalBudget;

        var keep = vm.Criteria.Where(c => c.CriterionId != 0).Select(c => c.CriterionId).ToHashSet();
        foreach (var existing in program.Criteria.Where(c => !keep.Contains(c.CriterionId)).ToList())
            existing.IsDeleted = true;

        foreach (var row in vm.Criteria)
        {
            var match = row.CriterionId == 0 ? null : program.Criteria.FirstOrDefault(c => c.CriterionId == row.CriterionId);
            if (match != null)
            {
                match.Name = row.Name!.Trim();
                match.Weight = row.Weight!.Value;
            }
            else
            {
                program.Criteria.Add(new RubricCriterion { Name = row.Name!.Trim(), Weight = row.Weight!.Value });
            }
        }

        await _db.SaveChangesAsync();
        Flash($"Program “{program.Name}” saved.");
        return RedirectToAction(nameof(Index), new { id = program.ProgramId });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var program = await _db.Programs.FirstOrDefaultAsync(p => p.ProgramId == id);
        if (program == null) return NotFound();

        bool inUse = await _db.Applications.AnyAsync(a => a.ProgramId == id)
                     || await _db.Disbursements.AnyAsync(d => d.ProgramId == id)
                     || await _db.BillingStatements.AnyAsync(s => s.ProgramId == id);
        if (inUse)
        {
            FlashError("This program has applications, stipends or statements and cannot be deleted.");
            return RedirectToAction(nameof(Index), new { id });
        }

        program.IsDeleted = true;
        await _db.SaveChangesAsync();
        Flash($"Program “{program.Name}” was soft deleted.");
        return RedirectToAction(nameof(Index));
    }
}
