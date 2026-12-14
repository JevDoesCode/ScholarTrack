using System.ComponentModel.DataAnnotations;
using ScholarTrack.Models;

namespace ScholarTrack.ViewModels;

public class ScholarRow
{
    public int ApplicationId { get; init; }
    public string Name { get; init; } = "";
    public string StudentId { get; init; } = "";
    public string Program { get; init; } = "";
    public int ProgramId { get; init; }
    public int Year { get; init; }
    public decimal? Gwa { get; init; }
    public string? Standing { get; init; }
    public string? Stipend { get; init; }
    public bool IsDeleted { get; init; }
}

public class ScholarsVM
{
    public Helpers.PagedList<ScholarRow> Rows { get; init; } = new();
    public int Total { get; init; }
    public int Good { get; init; }
    public int Warning { get; init; }
    public int Probation { get; init; }
    public int Terminated { get; init; }
    public int NoGrades { get; init; }
    public int OnHold { get; init; }
    public int ReleasedThisTerm { get; init; }
    public string CurrentTerm { get; init; } = "";
    public string? Standing { get; init; }
    public int? ProgramId { get; init; }
    public string? Q { get; init; }
    public string Sort { get; init; } = "name";
    public bool ShowDeleted { get; init; }
    public int DeletedCount { get; init; }
    public List<ScholarshipProgram> Programs { get; init; } = new();
}

public class ScholarEditVM
{
    public int ApplicationId { get; set; }

    [Required(ErrorMessage = "Enter the course.")]
    [StringLength(100)]
    public string Course { get; set; } = "";

    [Range(1, 10, ErrorMessage = "Enter a valid year level.")]
    public int YearLevel { get; set; } = 1;

    public int ProgramId { get; set; }
}

public class ScholarDetailVM
{
    public ScholarApplication App { get; init; } = null!;
    public List<TermRecord> Terms { get; init; } = new();
    public decimal? Cumulative { get; init; }
    public List<Disbursement> Stipends { get; init; } = new();
    public List<ScholarshipProgram> Programs { get; init; } = new();
    public ScholarEditVM Edit { get; init; } = new();
}
