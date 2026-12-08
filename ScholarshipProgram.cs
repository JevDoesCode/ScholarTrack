using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ScholarTrack.Models;

public class ScholarshipProgram
{
    [Key]
    public int ProgramId { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    // Eligibility rules. An applicant's GWA must be at or below MaxGwa (lower is better).
    [Column(TypeName = "decimal(3,2)")] public decimal MaxGwa { get; set; }
    [StringLength(200)] public string AllowedCourses { get; set; } = string.Empty;   // comma-separated, blank = any
    [StringLength(50)] public string AllowedYearLevels { get; set; } = string.Empty; // comma-separated, blank = any

    // Academic standing cut-offs (GWA at or below the value).
    [Column(TypeName = "decimal(3,2)")] public decimal GoodMaxGwa { get; set; } = 2.00m;
    [Column(TypeName = "decimal(3,2)")] public decimal WarningMaxGwa { get; set; } = 2.50m;
    [Column(TypeName = "decimal(3,2)")] public decimal ProbationMaxGwa { get; set; } = 3.00m;

    // Money.
    [Column(TypeName = "decimal(18,2)")] public decimal StipendAmount { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal TotalBudget { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal AllocatedAmount { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal DisbursedAmount { get; set; }

    [NotMapped]
    public decimal RemainingBudget => TotalBudget - DisbursedAmount;
}
