using ScholarTrack.Models;

namespace ScholarTrack.ViewModels;

public record DashboardStat(string Label, int Value);

public class DashboardViewModel
{
    public string Name { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public List<DashboardStat> Stats { get; set; } = new();
    public List<Announcement> Announcements { get; set; } = new();
}
