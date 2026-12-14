using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Helpers;
using ScholarTrack.Models;

namespace ScholarTrack.Controllers;

[Authorize]
public class NotificationsController : AppController
{
    private readonly AppDbContext _db;

    public NotificationsController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index(string? filter, int page = 1)
    {
        var mine = _db.Notifications.Where(n => n.UserId == CurrentUserId);
        if (filter == "new") mine = mine.Where(n => !n.IsRead);
        else if (filter == "read") mine = mine.Where(n => n.IsRead);
        else filter = null;
        var query = mine.OrderByDescending(n => n.CreatedAt);
        ViewBag.Filter = filter;
        ViewBag.Total = await _db.Notifications.CountAsync(n => n.UserId == CurrentUserId);
        ViewBag.Announcements = await _db.Announcements.OrderByDescending(a => a.CreatedAt).Take(5).ToListAsync();
        var list = await PagedList<Notification>.CreateAsync(query, page, 15);
        ViewBag.Unread = await _db.Notifications.CountAsync(n => n.UserId == CurrentUserId && !n.IsRead);
        return View(list);
    }

    [HttpPost]
    public async Task<IActionResult> Read(int id)
    {
        var n = await _db.Notifications.FirstOrDefaultAsync(x => x.NotifId == id && x.UserId == CurrentUserId);
        if (n == null) return NotFound();
        n.IsRead = true;
        await _db.SaveChangesAsync();
        return SafeRedirect(n.Url, nameof(Index), "Notifications");
    }

    [HttpPost]
    public async Task<IActionResult> ReadAll()
    {
        var unread = await _db.Notifications.Where(n => n.UserId == CurrentUserId && !n.IsRead).ToListAsync();
        foreach (var n in unread) n.IsRead = true;
        await _db.SaveChangesAsync();
        Flash(unread.Count == 0 ? "You have no unread notifications." : "All notifications marked as read.");
        return RedirectToAction(nameof(Index));
    }
}
