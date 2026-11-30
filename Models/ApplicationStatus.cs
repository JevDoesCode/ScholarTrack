namespace ScholarTrack.Models;

public enum ApplicationStatus
{
    Draft,
    Submitted,
    UnderReview,
    NeedsRevision,
    Approved,
    Rejected
}

public enum AllowanceStatus
{
    Pending,
    Released
}

public static class StatusExtensions
{
    public static string Label(this ApplicationStatus status) => status switch
    {
        ApplicationStatus.UnderReview => "Under Review",
        ApplicationStatus.NeedsRevision => "Needs Revision",
        _ => status.ToString()
    };
}
