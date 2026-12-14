using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;

namespace ScholarTrack.Services;

/// <summary>Sponsor billing statements: one per program and term, each stipend billed once.</summary>
public class BillingService
{
    private readonly AppDbContext _db;

    public BillingService(AppDbContext db) => _db = db;

    public IQueryable<Disbursement> Billable(int programId, string term)
        => _db.Disbursements.Where(d => d.ProgramId == programId && d.Term == term && d.BillingId == null &&
                                        (d.PaymentStatus == PayStatus.Released || d.PaymentStatus == PayStatus.Claimed));

    public async Task<(BillingStatement? Statement, ServiceResult Result)> GenerateAsync(int programId, string term)
    {
        var program = await _db.Programs.FirstOrDefaultAsync(p => p.ProgramId == programId);
        if (program == null) return (null, new ServiceResult(false, "Program not found."));

        var billable = await Billable(programId, term).ToListAsync();
        var existing = await _db.BillingStatements
            .FirstOrDefaultAsync(s => s.ProgramId == programId && s.Term == term && s.Status == BillStatus.Unpaid);

        if (billable.Count == 0)
        {
            if (existing != null)
                return (existing, new ServiceResult(true,
                    "A statement for this program and term already exists. No stipend was billed twice."));
            return (null, new ServiceResult(false, "There are no released stipends left to bill for this program and term."));
        }

        decimal alreadyBilled = 0m;
        BillingStatement statement;
        if (existing != null)
        {
            statement = existing;
            alreadyBilled = await _db.Disbursements.Where(d => d.BillingId == existing.BillingId).SumAsync(d => d.Amount);
        }
        else
        {
            statement = new BillingStatement
            {
                ProgramId = programId,
                Term = term,
                Status = BillStatus.Unpaid,
                BilledDate = DateTime.UtcNow
            };
            _db.BillingStatements.Add(statement);
        }

        foreach (var d in billable) d.Billing = statement;
        statement.TotalAmount = alreadyBilled + billable.Sum(d => d.Amount);

        await _db.SaveChangesAsync();
        return (statement, new ServiceResult(true,
            $"Statement generated for {program.Name} · {term} with {billable.Count} stipend(s)."));
    }

    public async Task<ServiceResult> MarkPaidAsync(int billingId)
    {
        var s = await _db.BillingStatements.FirstOrDefaultAsync(x => x.BillingId == billingId);
        if (s == null) return new ServiceResult(false, "Statement not found.");
        if (s.Status == BillStatus.Paid) return new ServiceResult(false, "This statement is already paid and locked.");
        s.Status = BillStatus.Paid;
        s.PaidDate = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return new ServiceResult(true, "Statement marked as paid. It is now locked.");
    }

    public async Task<ServiceResult> DeleteUnpaidAsync(int billingId)
    {
        var s = await _db.BillingStatements.FirstOrDefaultAsync(x => x.BillingId == billingId);
        if (s == null) return new ServiceResult(false, "Statement not found.");
        if (s.Status == BillStatus.Paid) return new ServiceResult(false, "Paid statements are locked and cannot be deleted.");

        var items = await _db.Disbursements.Where(d => d.BillingId == billingId).ToListAsync();
        foreach (var d in items) d.BillingId = null;   // stipends become billable again
        s.IsDeleted = true;
        await _db.SaveChangesAsync();
        return new ServiceResult(true, "Unpaid statement removed. Its stipends can be billed again.");
    }
}
