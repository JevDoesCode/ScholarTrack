using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Identity;

namespace ScholarTrack.Models;

// ---------- Constants ----------

public static class RoleNames
{
    public const string Student = "Student";
    public const string Evaluator = "Evaluator";
    public const string Admin = "Admin";
    public static readonly string[] All = { Student, Evaluator, Admin };
}

public static class AppStatus
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string UnderReview = "Under Review";
    public const string NeedsRevision = "Needs Revision";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public static readonly string[] All = { Draft, Submitted, UnderReview, NeedsRevision, Approved, Rejected };
}

public static class Standings
{
    public const string Good = "Good Standing";
    public const string Warning = "Warning";
    public const string Probation = "Probation";
    public const string Terminated = "Terminated";
    public static readonly string[] All = { Good, Warning, Probation, Terminated };
}

public static class PayStatus
{
    public const string Pending = "Pending";
    public const string OnHold = "On Hold";
    public const string Released = "Released";
    public const string Claimed = "Claimed";
    public const string Returned = "Returned";
}

public static class BillStatus
{
    public const string Unpaid = "Unpaid";
    public const string Paid = "Paid";
}

public static class DocTypes
{
    public const string Cor = "Certificate of Registration";
    public const string GradeSlip = "Grade Slip";
    public static readonly string[] Required = { Cor, GradeSlip };
}

public static class RequirementState
{
    public const string Pending = "Pending";
    public const string Verified = "Verified";
}

// ---------- Identity ----------

public class ApplicationUser : IdentityUser
{
    [Required, StringLength(150)]
    public string FullName { get; set; } = "";

    [StringLength(30)]
    public string? StudentId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public bool IsDeleted { get; set; }
}

// ---------- Programs & rubric ----------

public class ScholarshipProgram
{
    [Key] public int ProgramId { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    /// <summary>Maximum GWA allowed to qualify (1.00 is best, 5.00 is worst).</summary>
    public decimal MaxGwa { get; set; } = 2.50m;

    /// <summary>Comma separated list of allowed courses. Empty means any course.</summary>
    [StringLength(300)]
    public string AllowedCourses { get; set; } = "";

    public int MinYearLevel { get; set; } = 1;
    public int MaxYearLevel { get; set; } = 4;

    public decimal GoodMaxGwa { get; set; } = 2.00m;
    public decimal WarningMaxGwa { get; set; } = 2.50m;
    public decimal ProbationMaxGwa { get; set; } = 3.00m;

    public decimal TotalBudget { get; set; }
    public decimal AllocatedAmount { get; set; }
    public decimal DisbursedAmount { get; set; }

    /// <summary>Default stipend per scholar used when generating a payout schedule.</summary>
    public decimal DefaultStipend { get; set; }

    public bool IsDeleted { get; set; }

    [NotMapped]
    public decimal RemainingBudget => TotalBudget - DisbursedAmount;

    public List<RubricCriterion> Criteria { get; set; } = new();
}

public class RubricCriterion
{
    [Key] public int CriterionId { get; set; }
    public int ProgramId { get; set; }
    public ScholarshipProgram? Program { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    /// <summary>Weight in percent. All criteria of a program total 100.</summary>
    public decimal Weight { get; set; }

    public bool IsDeleted { get; set; }
}

// ---------- Applications ----------

public class ScholarApplication
{
    [Key] public int ApplicationId { get; set; }

    [Required, StringLength(450)]
    public string UserId { get; set; } = "";
    public ApplicationUser? User { get; set; }

    public int ProgramId { get; set; }
    public ScholarshipProgram? Program { get; set; }

    [Required, StringLength(30)]
    public string StudentId { get; set; } = "";

    [StringLength(100)]
    public string Course { get; set; } = "";

    public int YearLevel { get; set; } = 1;

    public decimal Gwa { get; set; }

    [StringLength(30)]
    public string Status { get; set; } = AppStatus.Draft;

    [StringLength(30)]
    public string RequirementStatus { get; set; } = RequirementState.Pending;

    public decimal? RubricScore { get; set; }

    public bool IsEligible { get; set; }

    [StringLength(500)]
    public string EligibilityNotes { get; set; } = "";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? SubmittedAt { get; set; }
    public DateTime? DecidedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    [StringLength(450)]
    public string? ReviewerId { get; set; }

    public bool IsDeleted { get; set; }

    public List<ApplicationDocument> Documents { get; set; } = new();
    public List<ApplicationComment> Comments { get; set; } = new();
    public List<RubricScore> RubricScores { get; set; } = new();
    public List<TermRecord> TermRecords { get; set; } = new();
    public List<Disbursement> Disbursements { get; set; } = new();
}

public class ApplicationDocument
{
    [Key] public int DocumentId { get; set; }
    public int ApplicationId { get; set; }
    public ScholarApplication? Application { get; set; }

    [Required, StringLength(60)]
    public string DocumentType { get; set; } = "";

    [Required, StringLength(255)]
    public string OriginalFileName { get; set; } = "";

    [Required, StringLength(255)]
    public string StoredFileName { get; set; } = "";

    public long FileSize { get; set; }
    public bool IsVerified { get; set; }

    [StringLength(150)]
    public string? VerifiedBy { get; set; }

    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
}

public class RubricScore
{
    [Key] public int ScoreId { get; set; }
    public int ApplicationId { get; set; }
    public ScholarApplication? Application { get; set; }
    public int CriterionId { get; set; }
    public RubricCriterion? Criterion { get; set; }
    public decimal Score { get; set; }
}

public class ApplicationComment
{
    [Key] public int CommentId { get; set; }
    public int ApplicationId { get; set; }
    public ScholarApplication? Application { get; set; }

    [Required, StringLength(450)]
    public string UserId { get; set; } = "";
    public ApplicationUser? User { get; set; }

    [Required, StringLength(2000)]
    public string Message { get; set; } = "";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

// ---------- Grades ----------

/// <summary>One academic term encoded by a scholar (with the uploaded grade proof).</summary>
public class TermRecord
{
    [Key] public int TermRecordId { get; set; }
    public int ApplicationId { get; set; }
    public ScholarApplication? Application { get; set; }

    [Required, StringLength(50)]
    public string AcademicTerm { get; set; } = "";

    public int TotalUnits { get; set; }
    public decimal ComputedGwa { get; set; }

    [StringLength(20)]
    public string StandingStatus { get; set; } = Standings.Good;

    public bool IsGradeVerified { get; set; }

    [StringLength(150)]
    public string? VerifiedBy { get; set; }
    public DateTime? VerifiedAt { get; set; }

    [StringLength(255)] public string? ProofStoredName { get; set; }
    [StringLength(255)] public string? ProofOriginalName { get; set; }
    public bool ClearerCopyRequested { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public bool IsDeleted { get; set; }

    public List<TermGrade> Grades { get; set; } = new();
}

public class TermGrade
{
    [Key] public int GradeId { get; set; }
    public int TermRecordId { get; set; }
    public TermRecord? TermRecord { get; set; }

    [Required, StringLength(50)]
    public string SubjectCode { get; set; } = "";

    public int Units { get; set; }
    public decimal GradeValue { get; set; }
    public bool IsDeleted { get; set; }
}

// ---------- Money ----------

public class Disbursement
{
    [Key] public int DisbursementId { get; set; }

    public int ApplicationId { get; set; }
    public ScholarApplication? Application { get; set; }

    public int ProgramId { get; set; }
    public ScholarshipProgram? Program { get; set; }

    [Required, StringLength(50)]
    public string Term { get; set; } = "";

    public decimal Amount { get; set; }
    public DateTime ScheduledDate { get; set; } = DateTime.UtcNow;

    [StringLength(20)]
    public string PaymentStatus { get; set; } = PayStatus.Pending;

    [StringLength(200)]
    public string? HoldReason { get; set; }

    [StringLength(255)] public string? AckFilePath { get; set; }
    [StringLength(255)] public string? AckOriginalName { get; set; }
    public DateTime? AckUploadedAt { get; set; }
    public DateTime? ReleasedAt { get; set; }

    public int? BillingId { get; set; }
    public BillingStatement? Billing { get; set; }

    public bool IsDeleted { get; set; }

    [NotMapped]
    public bool IsReleased => PaymentStatus == PayStatus.Released || PaymentStatus == PayStatus.Claimed;
}

public class BillingStatement
{
    [Key] public int BillingId { get; set; }

    public int ProgramId { get; set; }
    public ScholarshipProgram? Program { get; set; }

    [Required, StringLength(50)]
    public string Term { get; set; } = "";

    public decimal TotalAmount { get; set; }

    [StringLength(20)]
    public string Status { get; set; } = BillStatus.Unpaid;

    public DateTime BilledDate { get; set; } = DateTime.UtcNow;
    public DateTime? PaidDate { get; set; }
    public bool IsDeleted { get; set; }

    public List<Disbursement> Disbursements { get; set; } = new();
}

// ---------- Communication ----------

public class Notification
{
    [Key] public int NotifId { get; set; }

    [Required, StringLength(450)]
    public string UserId { get; set; } = "";
    public ApplicationUser? User { get; set; }

    [Required, StringLength(500)]
    public string Message { get; set; } = "";

    [StringLength(300)]
    public string? Url { get; set; }

    /// <summary>Used to avoid creating the same reminder twice for the same user.</summary>
    [StringLength(100)]
    public string? DedupeKey { get; set; }

    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Announcement
{
    [Key] public int AnnouncementId { get; set; }

    [Required, StringLength(150)]
    public string Title { get; set; } = "";

    [Required, StringLength(2000)]
    public string Body { get; set; } = "";

    [StringLength(150)]
    public string PostedBy { get; set; } = "";

    /// <summary>Optional deadline. A reminder is generated for every user as it gets close.</summary>
    public DateTime? DeadlineAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
}
