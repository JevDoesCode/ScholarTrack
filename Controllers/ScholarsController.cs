using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;
using ScholarTrack.Services;

namespace ScholarTrack.Controllers;

// The scholar registry: every student with an Approved application.
[Authorize(Roles = AppRoles.Staff)]
public class ScholarsController : Controller
{
    private readonly ApplicationDbContext _db;

    public ScholarsController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index(string? search, int? programId)
    {
        search = search?.Trim();
        IQueryable<ScholarApplication> query = _db.Applications.AsNoTracking()
            .Include(a => a.Program).Include(a => a.User).Include(a => a.TermGrades).Include(a => a.Disbursements)
            .Where(a => a.Status == ApplicationStatus.Approved);

        if (!string.IsNullOrEmpty(search))
            query = query.Where(a => a.User!.FullName.Contains(search) || a.StudentId.Contains(search));
        if (programId.HasValue) query = query.Where(a => a.ProgramId == programId.Value);

        var apps = await query.OrderBy(a => a.User!.FullName).ToListAsync();
        var rows = apps.Select(a =>
        {
            var grades = a.TermGrades.Where(g => g.Term == ScholarOptions.CurrentTerm).ToList();
            var stipend = a.Disbursements.FirstOrDefault(d => d.Term == ScholarOptions.CurrentTerm);
            return new ScholarRow
            {
                Application = a,
                Gwa = grades.Count > 0 ? GwaService.Calculate(grades) : null,
                Standing = grades.Count > 0 ? GwaService.Standing(GwaService.Calculate(grades), a.Program!) : "No grades",
                Stipend = stipend?.Status.ToString() ?? "None"
            };
        }).ToList();

        return View(new ScholarListViewModel
        {
            Rows = rows,
            Programs = await _db.Programs.AsNoTracking().OrderBy(p => p.Name).ToListAsync(),
            Search = search,
            ProgramId = programId
        });
    }
}
