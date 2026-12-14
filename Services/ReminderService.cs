using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Helpers;

namespace ScholarTrack.Services;

/// <summary>
/// Deadline reminders are generated on login and dashboard load (no emails, no SMS).
/// A reminder is created once per user and announcement thanks to the dedupe key.
/// </summary>
public class ReminderService
{
    private readonly AppDbContext _db;
    private readonly NotificationService _notes;

    public ReminderService(AppDbContext db, NotificationService notes)
    {
        _db = db;
        _notes = notes;
    }

    public async Task GenerateAsync(string userId, int daysAhead = 7)
    {
        var today = DateTime.UtcNow.Date;
        var limit = today.AddDays(daysAhead + 1);

        var due = await _db.Announcements
            .Where(a => a.DeadlineAt != null && a.DeadlineAt >= today && a.DeadlineAt < limit)
            .ToListAsync();

        foreach (var a in due)
        {
            _notes.Add(userId,
                $"Reminder: {a.Title} is due {Fmt.LongDate(a.DeadlineAt)}.",
                "/Dashboard",
                $"deadline:{a.AnnouncementId}");
        }

        if (due.Count > 0) await _db.SaveChangesAsync();
    }
}
