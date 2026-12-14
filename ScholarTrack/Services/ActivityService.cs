using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Helpers;
using ScholarTrack.Models;

namespace ScholarTrack.Services;

public class ActivityItem
{
    public string Icon { get; init; } = "file";
    public bool Highlight { get; init; }
    public string Text { get; init; } = "";
    public string Sub { get; init; } = "";
    public DateTime When { get; init; }
}

/// <summary>Builds the "Recent activity" feed from timestamps already stored on the records.</summary>
public class ActivityService
{
    private readonly AppDbContext _db;

    public ActivityService(AppDbContext db) => _db = db;

    public async Task<List<ActivityItem>> RecentAsync(bool includeFinance, int take = 5)
    {
        var items = new List<ActivityItem>();

        var submitted = await _db.Applications
            .Where(a => a.SubmittedAt != null)
            .OrderByDescending(a => a.SubmittedAt).Take(take)
            .Select(a => new { Name = a.User!.FullName, Program = a.Program!.Name, At = a.SubmittedAt!.Value })
            .ToListAsync();
        items.AddRange(submitted.Select(a => new ActivityItem
        {
            Icon = "send", Highlight = true,
            Text = $"{a.Name} submitted an application",
            Sub = $"{a.Program} · {Fmt.Ago(a.At)}",
            When = a.At
        }));

        var uploads = await _db.Documents
            .Where(d => d.Application!.SubmittedAt != null && d.UploadedAt > d.Application.SubmittedAt)
            .OrderByDescending(d => d.UploadedAt).Take(take)
            .Select(d => new { Name = d.Application!.User!.FullName, Program = d.Application.Program!.Name, d.DocumentType, At = d.UploadedAt })
            .ToListAsync();
        items.AddRange(uploads.Select(d => new ActivityItem
        {
            Icon = "upload",
            Text = $"{d.Name} uploaded a new {d.DocumentType.ToLower()}",
            Sub = $"{d.Program} · {Fmt.Ago(d.At)}",
            When = d.At
        }));

        var terms = await _db.TermRecords
            .OrderByDescending(t => t.UpdatedAt ?? t.CreatedAt).Take(take)
            .Select(t => new { Name = t.Application!.User!.FullName, t.AcademicTerm, At = t.UpdatedAt ?? t.CreatedAt })
            .ToListAsync();
        items.AddRange(terms.Select(t => new ActivityItem
        {
            Icon = "file",
            Text = $"{t.Name} encoded term grades",
            Sub = $"{t.AcademicTerm} · {Fmt.Ago(t.At)}",
            When = t.At
        }));

        if (includeFinance)
        {
            var decisions = await _db.Applications
                .Where(a => a.DecidedAt != null)
                .OrderByDescending(a => a.DecidedAt).Take(take)
                .Select(a => new { Name = a.User!.FullName, Program = a.Program!.Name, a.Status, At = a.DecidedAt!.Value })
                .ToListAsync();
            items.AddRange(decisions.Select(a => new ActivityItem
            {
                Icon = a.Status == AppStatus.Approved ? "check" : "x",
                Text = $"{a.Name} {(a.Status == AppStatus.Approved ? "approved" : "rejected")}",
                Sub = $"{a.Program} · {Fmt.Ago(a.At)}",
                When = a.At
            }));

            var releases = await _db.Disbursements
                .Where(d => d.ReleasedAt != null)
                .OrderByDescending(d => d.ReleasedAt).Take(take)
                .Select(d => new { Name = d.Application!.User!.FullName, d.Amount, At = d.ReleasedAt!.Value })
                .ToListAsync();
            items.AddRange(releases.Select(d => new ActivityItem
            {
                Icon = "dollar",
                Text = $"Stipend released to {d.Name}",
                Sub = $"{Fmt.PesoShort(d.Amount)} · {Fmt.Ago(d.At)}",
                When = d.At
            }));
        }

        return items.OrderByDescending(i => i.When).Take(take).ToList();
    }
}
