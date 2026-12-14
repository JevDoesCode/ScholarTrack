using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Helpers;
using ScholarTrack.Models;

namespace ScholarTrack.Services;

public record ServiceResult(bool Ok, string Message);

/// <summary>Stipend schedule, compliance hold/release logic and program budget reconciliation.</summary>
public class DisbursementService
{
    private readonly AppDbContext _db;
    private readonly NotificationService _notes;

    public DisbursementService(AppDbContext db, NotificationService notes)
    {
        _db = db;
        _notes = notes;
    }

    /// <summary>Allocated = every scheduled stipend not returned. Disbursed = released stipends.</summary>
    public async Task RecalculateFundsAsync(int programId)
    {
        var program = await _db.Programs.FirstOrDefaultAsync(p => p.ProgramId == programId);
        if (program == null) return;

        var rows = await _db.Disbursements
            .Where(d => d.ProgramId == programId && d.PaymentStatus != PayStatus.Returned)
            .Select(d => new { d.Amount, d.PaymentStatus })
            .ToListAsync();

        program.AllocatedAmount = rows.Sum(r => r.Amount);
        program.DisbursedAmount = rows
            .Where(r => r.PaymentStatus == PayStatus.Released || r.PaymentStatus == PayStatus.Claimed)
            .Sum(r => r.Amount);
        await _db.SaveChangesAsync();
    }

    private async Task<ComplianceResult> EvaluateAsync(ScholarApplication app, string term)
    {
        var records = await _db.TermRecords.Where(t => t.ApplicationId == app.ApplicationId).ToListAsync();
        return StipendCompliance.Evaluate(app.RequirementStatus, StipendCompliance.Governing(records, term));
    }

    /// <summary>Creates a stipend for each approved scholar of the program that has none for the term yet.</summary>
    public async Task<int> GenerateScheduleAsync(int? programId, string term, decimal? amountOverride)
    {
        var apps = await _db.Applications
            .Include(a => a.Program)
            .Where(a => a.Status == AppStatus.Approved && (programId == null || a.ProgramId == programId))
            .ToListAsync();

        int created = 0;
        var touched = new HashSet<int>();
        foreach (var app in apps)
        {
            bool exists = await _db.Disbursements.AnyAsync(d =>
                d.ApplicationId == app.ApplicationId && d.Term == term && d.PaymentStatus != PayStatus.Returned);
            if (exists) continue;

            decimal amount = amountOverride ?? app.Program!.DefaultStipend;
            if (amount <= 0) continue;

            var result = await EvaluateAsync(app, term);
            var d = new Disbursement
            {
                ApplicationId = app.ApplicationId,
                ProgramId = app.ProgramId,
                Term = term,
                Amount = amount,
                ScheduledDate = DateTime.UtcNow,
                PaymentStatus = result.IsCompliant ? PayStatus.Pending : PayStatus.OnHold,
                HoldReason = result.HoldReason
            };
            _db.Disbursements.Add(d);
            _notes.Add(app.UserId,
                result.IsCompliant
                    ? $"Stipend {Fmt.PesoShort(amount)} scheduled for {term}."
                    : $"Stipend {Fmt.PesoShort(amount)} for {term} is on hold: {result.HoldReason}.",
                "/MyStipends");
            touched.Add(app.ProgramId);
            created++;
        }

        await _db.SaveChangesAsync();
        foreach (var pid in touched) await RecalculateFundsAsync(pid);
        return created;
    }

    /// <summary>Re-checks Pending and On Hold stipends of a scholar after documents or grades changed.</summary>
    public async Task ReevaluateAsync(int applicationId)
    {
        var app = await _db.Applications.FirstOrDefaultAsync(a => a.ApplicationId == applicationId);
        if (app == null) return;

        var open = await _db.Disbursements
            .Where(d => d.ApplicationId == applicationId &&
                        (d.PaymentStatus == PayStatus.Pending || d.PaymentStatus == PayStatus.OnHold))
            .ToListAsync();
        if (open.Count == 0) return;

        foreach (var d in open)
        {
            var result = await EvaluateAsync(app, d.Term);
            if (result.IsCompliant)
            {
                if (d.PaymentStatus == PayStatus.OnHold)
                    _notes.Add(app.UserId, $"Your {d.Term} stipend is cleared and ready for release.", "/MyStipends");
                d.PaymentStatus = PayStatus.Pending;
                d.HoldReason = null;
            }
            else
            {
                if (d.PaymentStatus == PayStatus.Pending || d.HoldReason != result.HoldReason)
                    _notes.Add(app.UserId, $"Your {d.Term} stipend is on hold: {result.HoldReason}.", "/MyStipends");
                d.PaymentStatus = PayStatus.OnHold;
                d.HoldReason = result.HoldReason;
            }
        }
        await _db.SaveChangesAsync();
    }

    public async Task<ServiceResult> ReleaseAsync(int disbursementId)
    {
        var d = await _db.Disbursements
            .Include(x => x.Application)
            .Include(x => x.Program)
            .FirstOrDefaultAsync(x => x.DisbursementId == disbursementId);
        if (d == null || d.Application == null || d.Program == null)
            return new ServiceResult(false, "Stipend not found.");
        if (d.PaymentStatus != PayStatus.Pending && d.PaymentStatus != PayStatus.OnHold)
            return new ServiceResult(false, $"This stipend is already {d.PaymentStatus.ToLower()}.");

        if (d.Application.Status != AppStatus.Approved || d.Application.IsDeleted)
            return new ServiceResult(false, "Release blocked. Only approved scholars can receive stipends.");

        var result = await EvaluateAsync(d.Application, d.Term);
        if (!result.IsCompliant)
        {
            d.PaymentStatus = PayStatus.OnHold;
            d.HoldReason = result.HoldReason;
            await _db.SaveChangesAsync();
            return new ServiceResult(false, $"Release blocked. The stipend is on hold: {result.HoldReason}.");
        }

        if (d.Amount > d.Program.RemainingBudget)
            return new ServiceResult(false, $"Release blocked. {d.Program.Name} only has {Fmt.Peso(d.Program.RemainingBudget)} remaining.");

        d.PaymentStatus = PayStatus.Released;
        d.HoldReason = null;
        d.ReleasedAt = DateTime.UtcNow;
        _notes.Add(d.Application.UserId,
            $"Stipend {Fmt.PesoShort(d.Amount)} released for {d.Term}. Please upload your signed acknowledgment.",
            "/MyStipends");
        await _db.SaveChangesAsync();
        await RecalculateFundsAsync(d.ProgramId);
        return new ServiceResult(true, $"Released {Fmt.Peso(d.Amount)} to the scholar.");
    }

    public async Task<ServiceResult> ReturnAsync(int disbursementId)
    {
        var d = await _db.Disbursements.Include(x => x.Application)
            .FirstOrDefaultAsync(x => x.DisbursementId == disbursementId);
        if (d == null) return new ServiceResult(false, "Stipend not found.");
        if (!d.IsReleased) return new ServiceResult(false, "Only released stipends can be marked as returned.");
        if (d.BillingId != null) return new ServiceResult(false, "This stipend is already on a billing statement.");

        d.PaymentStatus = PayStatus.Returned;
        if (d.Application != null)
            _notes.Add(d.Application.UserId, $"Your {d.Term} stipend was marked as returned.", "/MyStipends");
        await _db.SaveChangesAsync();
        await RecalculateFundsAsync(d.ProgramId);
        return new ServiceResult(true, "Stipend marked as returned and the amount went back to the program budget.");
    }

    /// <summary>Soft deletes a stipend that has not been released yet.</summary>
    public async Task<ServiceResult> DeleteUnreleasedAsync(int disbursementId)
    {
        var d = await _db.Disbursements.FirstOrDefaultAsync(x => x.DisbursementId == disbursementId);
        if (d == null) return new ServiceResult(false, "Stipend not found.");
        if (d.IsReleased) return new ServiceResult(false, "Released stipends cannot be deleted.");
        d.IsDeleted = true;
        await _db.SaveChangesAsync();
        await RecalculateFundsAsync(d.ProgramId);
        return new ServiceResult(true, "Stipend removed from the schedule.");
    }
}
