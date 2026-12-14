using Microsoft.EntityFrameworkCore;
using ScholarTrack.Data;
using ScholarTrack.Models;

namespace ScholarTrack.Services;

/// <summary>Creates in-app notifications. Callers are responsible for SaveChangesAsync.</summary>
public class NotificationService
{
    private readonly AppDbContext _db;

    public NotificationService(AppDbContext db) => _db = db;

    public void Add(string userId, string message, string? url = null, string? dedupeKey = null)
    {
        if (dedupeKey != null)
        {
            bool exists = _db.Notifications.Any(n => n.UserId == userId && n.DedupeKey == dedupeKey)
                          || _db.Notifications.Local.Any(n => n.UserId == userId && n.DedupeKey == dedupeKey);
            if (exists) return;
        }

        _db.Notifications.Add(new Notification
        {
            UserId = userId,
            Message = message.Length > 500 ? message[..500] : message,
            Url = url,
            DedupeKey = dedupeKey,
            CreatedAt = DateTime.UtcNow
        });
    }

    public async Task<List<string>> UserIdsInRoleAsync(string role)
    {
        return await (from ur in _db.UserRoles
                      join r in _db.Roles on ur.RoleId equals r.Id
                      join u in _db.Users on ur.UserId equals u.Id
                      where r.Name == role && !u.IsDeleted
                      select u.Id).Distinct().ToListAsync();
    }

    public async Task AddForRoleAsync(string role, string message, string? url = null)
    {
        foreach (var id in await UserIdsInRoleAsync(role))
            Add(id, message, url);
    }
}
