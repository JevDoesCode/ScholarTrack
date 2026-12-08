using ScholarTrack.Data;
using ScholarTrack.Models;

namespace ScholarTrack.Services;

public class NotificationService
{
    private readonly ApplicationDbContext _db;

    public NotificationService(ApplicationDbContext db)
    {
        _db = db;
    }

    // Adds a notification. The caller saves changes.
    public void Add(string userId, string message)
    {
        _db.Notifications.Add(new Notification { UserId = userId, Message = message });
    }
}
