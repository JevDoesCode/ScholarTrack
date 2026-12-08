using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ScholarTrack.Models;

public class TermGrade
{
    [Key] public int GradeId { get; set; }
    public int ApplicationId { get; set; }
    public ScholarApplication? Application { get; set; }
    [StringLength(30)] public string AcademicTerm { get; set; } = string.Empty;
    [StringLength(30)] public string SubjectCode { get; set; } = string.Empty;
    public int Units { get; set; }
    [Column(TypeName = "decimal(3,2)")] public decimal GradeValue { get; set; }
    public bool IsGradeVerified { get; set; }
    public bool IsDeleted { get; set; }
}

public class Disbursement
{
    [Key] public int DisbursementId { get; set; }
    public int ApplicationId { get; set; }
    public ScholarApplication? Application { get; set; }
    public int ProgramId { get; set; }
    public ScholarshipProgram? Program { get; set; }
    [StringLength(30)] public string Term { get; set; } = string.Empty;
    [Column(TypeName = "decimal(18,2)")] public decimal Amount { get; set; }
    public DateTime ScheduledDate { get; set; }
    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Pending;
    [StringLength(300)] public string HoldReason { get; set; } = string.Empty;
    public string? AckFilePath { get; set; }
    public int? BillingId { get; set; }
    public BillingStatement? Billing { get; set; }
    public bool IsDeleted { get; set; }
}

public class BillingStatement
{
    [Key] public int BillingId { get; set; }
    public int ProgramId { get; set; }
    public ScholarshipProgram? Program { get; set; }
    [StringLength(30)] public string Term { get; set; } = string.Empty;
    [Column(TypeName = "decimal(18,2)")] public decimal TotalAmount { get; set; }
    public BillingStatus Status { get; set; } = BillingStatus.Unpaid;
    public DateTime BilledDate { get; set; } = DateTime.UtcNow;
    public DateTime? PaidDate { get; set; }
    public bool IsDeleted { get; set; }
    public List<Disbursement> Disbursements { get; set; } = new();
}

public class Notification
{
    [Key] public int NotifId { get; set; }
    public string UserId { get; set; } = string.Empty;
    [StringLength(300)] public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Announcement
{
    [Key] public int AnnouncementId { get; set; }
    [StringLength(120)] public string Title { get; set; } = string.Empty;
    [StringLength(1000)] public string Body { get; set; } = string.Empty;
    [StringLength(256)] public string PostedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class RubricCriterion
{
    [Key] public int CriterionId { get; set; }
    public int ProgramId { get; set; }
    [StringLength(80)] public string Name { get; set; } = string.Empty;
    [Column(TypeName = "decimal(5,2)")] public decimal Weight { get; set; }
}

public class RubricScore
{
    [Key] public int ScoreId { get; set; }
    public int ApplicationId { get; set; }
    public ScholarApplication? Application { get; set; }
    public int CriterionId { get; set; }
    [Column(TypeName = "decimal(5,2)")] public decimal Score { get; set; }
}
