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
public class StipendsController : AppController
{
    private readonly AppDbContext _db;
    private readonly DisbursementService _disb;
    private readonly BillingService _billing;

    public StipendsController(AppDbContext db, DisbursementService disb, BillingService billing)
    {
        _db = db;
        _disb = disb;
        _billing = billing;
    }

    private static IQueryable<StipendRow> ToRows(IQueryable<Disbursement> q) => q.Select(d => new StipendRow
    {
        DisbursementId = d.DisbursementId,
        Name = d.Application!.User!.FullName,
        StudentId = d.Application.StudentId,
        Program = d.Program!.Name,
        Term = d.Term,
        Amount = d.Amount,
        Status = d.PaymentStatus,
        HoldReason = d.HoldReason,
        BillingId = d.BillingId,
        HasReceipt = d.AckFilePath != null,
        ReleasedAt = d.ReleasedAt
    });

    public async Task<IActionResult> Index(string tab = "stipends", string? term = null, string? status = null,
        int? previewProgramId = null, string? previewTerm = null, int? statementId = null, int page = 1)
    {
        var programs = await _db.Programs.OrderBy(p => p.Name).ToListAsync();
        var usedTerms = await _db.Disbursements.Select(d => d.Term).Distinct().ToListAsync();
        var termOptions = usedTerms.Concat(AcademicTerms.Options()).Distinct().OrderByDescending(t => t).ToList();

        // ---- stipends list ----
        var baseQ = _db.Disbursements.AsQueryable();
        if (!string.IsNullOrEmpty(term)) baseQ = baseQ.Where(d => d.Term == term);

        var listQ = baseQ;
        if (!string.IsNullOrEmpty(status)) listQ = listQ.Where(d => d.PaymentStatus == status);
        var stipends = await PagedList<StipendRow>.CreateAsync(ToRows(listQ.OrderByDescending(d => d.DisbursementId)), page, 10);

        // ---- statement preview ----
        int previewProgram = previewProgramId ?? programs.FirstOrDefault()?.ProgramId ?? 0;
        string pTerm = !string.IsNullOrEmpty(previewTerm) ? previewTerm
            : (usedTerms.Contains(AcademicTerms.Current()) ? AcademicTerms.Current() : usedTerms.OrderByDescending(t => t).FirstOrDefault() ?? AcademicTerms.Current());
        var billable = await _billing.Billable(previewProgram, pTerm).Select(d => d.Amount).ToListAsync();

        // ---- billing tab ----
        var statements = await _db.BillingStatements.Include(s => s.Program)
            .OrderByDescending(s => s.BilledDate).ThenByDescending(s => s.BillingId).ToListAsync();
        var counts = await _db.Disbursements.Where(d => d.BillingId != null)
            .GroupBy(d => d.BillingId!.Value).Select(g => new { Id = g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Id, x => x.N);
        var rows = statements.Select(s => new StatementRow { Statement = s, Count = counts.TryGetValue(s.BillingId, out var n) ? n : 0 }).ToList();
        var selected = rows.FirstOrDefault(r => r.Statement.BillingId == statementId) ?? rows.FirstOrDefault();
        var selectedItems = selected == null
            ? new List<StipendRow>()
            : await ToRows(_db.Disbursements.Where(d => d.BillingId == selected.Statement.BillingId)).ToListAsync();

        return View(new StipendsVM
        {
            Tab = tab,
            Funds = programs.Select(p => new FundRow
            {
                ProgramId = p.ProgramId,
                Name = p.Name,
                Total = p.TotalBudget,
                Allocated = p.AllocatedAmount,
                Disbursed = p.DisbursedAmount
            }).ToList(),
            Stipends = stipends,
            Term = term ?? "",
            Status = status,
            TermOptions = termOptions,
            Programs = programs,
            DefaultTerm = AcademicTerms.Current(),
            CountAll = await baseQ.CountAsync(),
            CountPending = await baseQ.CountAsync(d => d.PaymentStatus == PayStatus.Pending),
            CountOnHold = await baseQ.CountAsync(d => d.PaymentStatus == PayStatus.OnHold),
            CountReleased = await baseQ.CountAsync(d => d.PaymentStatus == PayStatus.Released || d.PaymentStatus == PayStatus.Claimed),
            PreviewProgramId = previewProgram,
            PreviewTerm = pTerm,
            PreviewCount = billable.Count,
            PreviewTotal = billable.Sum(),
            PreviewUnit = billable.Count > 0 ? billable[0] : 0,
            PreviewSameAmount = billable.Count > 0 && billable.All(a => a == billable[0]),
            Statements = rows,
            Selected = selected,
            SelectedItems = selectedItems
        });
    }

    [HttpPost]
    public async Task<IActionResult> GenerateSchedule(int? programId, string? term, decimal? amount, string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(term)) { FlashError("Choose a term."); return SafeRedirect(returnUrl, nameof(Index), "Stipends"); }
        if (amount != null && amount <= 0) { FlashError("The stipend amount must be greater than zero."); return SafeRedirect(returnUrl, nameof(Index), "Stipends"); }

        int created = await _disb.GenerateScheduleAsync(programId, term, amount);
        if (created == 0) FlashError("No new stipends were created. Every approved scholar already has one for this term, or the program has no stipend amount set.");
        else Flash($"{created} stipend(s) scheduled for {term}. Scholars that are not compliant were placed on hold.");
        return SafeRedirect(returnUrl, nameof(Index), "Stipends");
    }

    [HttpPost]
    public async Task<IActionResult> Release(int id, string? returnUrl)
    {
        var result = await _disb.ReleaseAsync(id);
        if (result.Ok) Flash(result.Message); else FlashError(result.Message);
        return SafeRedirect(returnUrl, nameof(Index), "Stipends");
    }

    [HttpPost]
    public async Task<IActionResult> Return(int id, string? returnUrl)
    {
        var result = await _disb.ReturnAsync(id);
        if (result.Ok) Flash(result.Message); else FlashError(result.Message);
        return SafeRedirect(returnUrl, nameof(Index), "Stipends");
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id, string? returnUrl)
    {
        var result = await _disb.DeleteUnreleasedAsync(id);
        if (result.Ok) Flash(result.Message); else FlashError(result.Message);
        return SafeRedirect(returnUrl, nameof(Index), "Stipends");
    }
}
