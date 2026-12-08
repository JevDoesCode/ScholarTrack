namespace ScholarTrack.Models;

public enum ApplicationStatus { Draft, Submitted, UnderReview, NeedsRevision, Approved, Rejected }
public enum PaymentStatus { Pending, OnHold, Released, Claimed, Returned }
public enum BillingStatus { Unpaid, Paid }
public enum Standing { GoodStanding, Warning, Probation, Terminated }

public static class StatusExtensions
{
    public static string Label(this ApplicationStatus status) => status switch
    {
        ApplicationStatus.UnderReview => "Under Review",
        ApplicationStatus.NeedsRevision => "Needs Revision",
        _ => status.ToString()
    };

    public static string Label(this PaymentStatus status) => status == PaymentStatus.OnHold ? "On Hold" : status.ToString();

    public static string Label(this Standing standing) => standing == Standing.GoodStanding ? "Good Standing" : standing.ToString();
}
