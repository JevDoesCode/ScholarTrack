using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;

namespace ScholarTrack.Services;

public class StipendService
{
    private readonly ApplicationDbContext _db;
    private readonly NotificationService _notify;

    public StipendService(ApplicationDbContext db, NotificationService notify)
    {
        _db = db;
        _notify = notify;
    }

    // Re-checks every open stipend: non-compliant ones go On Hold with a reason, compliant ones become Pending.
    public async Task RefreshAsync()
    {
        var open = await _db.Disbursements
            .Where(d => d.PaymentStatus == PaymentStatus.Pending || d.PaymentStatus == PaymentStatus.OnHold)
            .Include(d => d.Program)
            .Include(d => d.Application).ThenInclude(a => a!.Documents)
            .ToListAsync();
        if (open.Count == 0) return;

        var appIds = open.Select(d => d.ApplicationId).Distinct().ToList();
        var grades = await _db.TermGrades.Where(g => appIds.Contains(g.ApplicationId)).ToListAsync();

        foreach (var d in open)
        {
            var termGrades = grades.Where(g => g.ApplicationId == d.ApplicationId && g.AcademicTerm == d.Term).ToList();
            var reasons = ComplianceService.HoldReasons(d.Application!, d.Program!, termGrades);
            var next = reasons.Count > 0 ? PaymentStatus.OnHold : PaymentStatus.Pending;
            var text = string.Join("; ", reasons);

            if (d.PaymentStatus != next || d.HoldReason != text)
            {
                if (next == PaymentStatus.OnHold && d.PaymentStatus != PaymentStatus.OnHold)
                {
                    _notify.Add(d.Application!.UserId, $"Your stipend is on hold: {text}.");
                }
                d.PaymentStatus = next;
                d.HoldReason = text;
            }
        }
        await _db.SaveChangesAsync();
    }
}
