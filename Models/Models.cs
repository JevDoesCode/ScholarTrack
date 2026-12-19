using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Identity;

namespace ScholarTrack.Models;

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
}

public static class AppRoles
{
    public const string Student = "Student";
    public const string Evaluator = "Evaluator";
    public const string Admin = "Admin";
    public const string Staff = "Evaluator,Admin";
}

public static class ScholarOptions
{
    public const string CurrentTerm = "1st Sem 2026-2027";
    public const long MaxFileBytes = 5 * 1024 * 1024;
    public static readonly string[] RequiredDocs = { "Certificate of Registration", "Grade Slip" };
}

public enum ApplicationStatus { Draft, Submitted, NeedsRevision, Approved, Rejected }

public enum PaymentStatus { Pending, OnHold, Released }

public class ScholarshipProgram
{
    [Key]
    public int ProgramId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal MaxGwa { get; set; }
    public string AllowedCourses { get; set; } = "Any";
    public decimal GoodMaxGwa { get; set; } = 2.00m;
    public decimal WarningMaxGwa { get; set; } = 2.50m;
    public decimal ProbationMaxGwa { get; set; } = 3.00m;
    public decimal StipendAmount { get; set; }
    public decimal TotalBudget { get; set; }
    public decimal DisbursedAmount { get; set; }

    [NotMapped]
    public decimal RemainingBudget => TotalBudget - DisbursedAmount;
}

public class ScholarApplication
{
    [Key]
    public int ApplicationId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser? User { get; set; }
    public string StudentId { get; set; } = string.Empty;
    public int ProgramId { get; set; }
    public ScholarshipProgram? Program { get; set; }
    public string Course { get; set; } = string.Empty;
    public int YearLevel { get; set; }
    public decimal Gwa { get; set; }
    public ApplicationStatus Status { get; set; } = ApplicationStatus.Draft;
    public bool IsEligible { get; set; }
    public string EligibilityNote { get; set; } = string.Empty;
    public string EvaluatorNote { get; set; } = string.Empty;
    public DateTime? SubmittedAt { get; set; }

    public List<ApplicationDocument> Documents { get; set; } = new();
    public List<TermGrade> TermGrades { get; set; } = new();
    public List<Disbursement> Disbursements { get; set; } = new();
}

public class ApplicationDocument
{
    [Key]
    public int DocumentId { get; set; }
    public int ApplicationId { get; set; }
    public ScholarApplication? Application { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public bool IsVerified { get; set; }
}

public class TermGrade
{
    [Key]
    public int GradeId { get; set; }
    public int ApplicationId { get; set; }
    public ScholarApplication? Application { get; set; }
    public string Term { get; set; } = ScholarOptions.CurrentTerm;
    public string SubjectCode { get; set; } = string.Empty;
    public int Units { get; set; }
    public decimal GradeValue { get; set; }
    public bool IsVerified { get; set; }
}

public class Disbursement
{
    [Key]
    public int DisbursementId { get; set; }
    public int ApplicationId { get; set; }
    public ScholarApplication? Application { get; set; }
    public int ProgramId { get; set; }
    public ScholarshipProgram? Program { get; set; }
    public string Term { get; set; } = ScholarOptions.CurrentTerm;
    public decimal Amount { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public string HoldReason { get; set; } = string.Empty;
}
