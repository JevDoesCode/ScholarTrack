using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ScholarTrack.Models;

public class ScholarApplication
{
    [Key]
    public int ApplicationId { get; set; }

    public string UserId { get; set; } = string.Empty;
    public ApplicationUser? User { get; set; }

    public int ProgramId { get; set; }
    public ScholarshipProgram? Program { get; set; }

    [StringLength(30)] public string StudentId { get; set; } = string.Empty;
    [StringLength(50)] public string Course { get; set; } = string.Empty;
    public int YearLevel { get; set; } = 1;
    [Column(TypeName = "decimal(3,2)")] public decimal Gwa { get; set; }

    public ApplicationStatus Status { get; set; } = ApplicationStatus.Draft;

    public bool IsEligible { get; set; } = true;
    [StringLength(500)] public string EligibilityReasons { get; set; } = string.Empty;

    // Weighted evaluator score out of 100, set when rubric scores are saved.
    [Column(TypeName = "decimal(5,2)")] public decimal? RubricScore { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? SubmittedAt { get; set; }
    public DateTime? DecidedAt { get; set; }
    public bool IsDeleted { get; set; }

    public List<ApplicationDocument> Documents { get; set; } = new();
    public List<ApplicationComment> Comments { get; set; } = new();
    public List<RubricScore> Scores { get; set; } = new();
    public List<TermGrade> TermGrades { get; set; } = new();
    public List<Disbursement> Disbursements { get; set; } = new();
}
