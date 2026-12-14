using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;
using ScholarTrack.Services;

namespace ScholarTrack.Controllers;

[Authorize(Roles = RoleNames.Admin)]
public class AnnouncementsController : AppController
{
    private readonly AppDbContext _db;
    private readonly NotificationService _notes;

    public AnnouncementsController(AppDbContext db, NotificationService notes)
    {
        _db = db;
        _notes = notes;
    }

    [HttpPost]
    public async Task<IActionResult> Create(string? title, string? body, DateTime? deadline)
    {
        title = (title ?? "").Trim();
        body = (body ?? "").Trim();
        if (title.Length == 0 || body.Length == 0)
        {
            FlashError("An announcement needs a title and a message.");
            return RedirectToDashboard();
        }

        var me = await _db.Users.FirstAsync(u => u.Id == CurrentUserId);
        var ann = new Announcement
        {
            Title = title.Length > 150 ? title[..150] : title,
            Body = body.Length > 2000 ? body[..2000] : body,
            PostedBy = me.FullName,
            DeadlineAt = deadline?.Date
        };
        _db.Announcements.Add(ann);

        var recipients = await _db.Users.Where(u => !u.IsDeleted && u.Id != me.Id).Select(u => u.Id).ToListAsync();
        foreach (var uid in recipients)
            _notes.Add(uid, $"Announcement: {ann.Title}", "/Dashboard");

        await _db.SaveChangesAsync();
        Flash($"Announcement posted. {recipients.Count} user(s) notified.");
        return RedirectToDashboard();
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var ann = await _db.Announcements.FirstOrDefaultAsync(a => a.AnnouncementId == id);
        if (ann == null) return NotFound();
        ann.IsDeleted = true;
        await _db.SaveChangesAsync();
        Flash("Announcement removed.");
        return RedirectToDashboard();
    }
}
