using ScholarTrack.Models;
using ScholarTrack.Services;

namespace ScholarTrack.ViewModels;

public class QueueRow
{
    public int ApplicationId { get; init; }
    public string Name { get; init; } = "";
    public string StudentId { get; init; } = "";
    public string Program { get; init; } = "";
    public decimal Gwa { get; init; }
    public string Status { get; init; } = "";
    public bool IsEligible { get; init; }
    public decimal? RubricScore { get; init; }
    public DateTime? SubmittedAt { get; init; }
}

public class AdminDashboardVM
{
    public string FirstName { get; init; } = "";
    public int Awaiting { get; init; }
    public int AwaitingNew { get; init; }
    public int NeedsRevision { get; init; }
    public int Approved { get; init; }
    public int ApprovedNew { get; init; }
    public int OnHold { get; init; }
    public int TotalApps { get; init; }
    public int InReview { get; init; }
    public int Rejected { get; init; }
    public List<QueueRow> Queue { get; init; } = new();
    public List<ActivityItem> Activity { get; init; } = new();
    public List<Announcement> Announcements { get; init; } = new();
}

public class EvaluatorDashboardVM
{
    public string FirstName { get; init; } = "";
    public int Awaiting { get; init; }
    public int NeedsRevision { get; init; }
    public int GradesToVerify { get; init; }
    public List<QueueRow> Queue { get; init; } = new();
    public List<ActivityItem> Activity { get; init; } = new();
    public List<Announcement> Announcements { get; init; } = new();
}

public class StudentDashboardVM
{
    public string FirstName { get; init; } = "";
    public ScholarApplication? App { get; init; }
    public TermRecord? LatestTerm { get; init; }
    public decimal? GwaDelta { get; init; }
    public decimal? Cumulative { get; init; }
    public int TermCount { get; init; }
    public Disbursement? NextStipend { get; init; }
    public string? NextDeadlineTitle { get; init; }
    public DateTime? NextDeadline { get; init; }
    public List<Notification> Notifications { get; init; } = new();
    public List<Announcement> Announcements { get; init; } = new();
    public string? LastEvaluatorComment { get; init; }
}
