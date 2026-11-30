using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ScholarTrack.Models;

public class ScholarshipProgram
{
    [Key]
    public int ProgramId { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    // Lower is better. An applicant's GWA must be at or below this value.
    [Column(TypeName = "decimal(3,2)")]
    public decimal MaxGwa { get; set; }

    // Comma-separated, for example "BSIT,BSCS". Blank means any course.
    [StringLength(200)]
    public string AllowedCourses { get; set; } = string.Empty;

    // Comma-separated, for example "1,2,3,4". Blank means any year level.
    [StringLength(50)]
    public string AllowedYearLevels { get; set; } = string.Empty;
}
