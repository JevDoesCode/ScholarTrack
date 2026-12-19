namespace ScholarTrack.Models;

public class GradeRow
{
    public string? SubjectCode { get; set; }
    public int? Units { get; set; }
    public decimal? Grade { get; set; }
}

public class GradesViewModel
{
    public ScholarApplication Application { get; set; } = null!;
    public List<GradeRow> Rows { get; set; } = new();
    public bool HasGrades { get; set; }
    public bool IsVerified { get; set; }
    public decimal Gwa { get; set; }
    public string Standing { get; set; } = string.Empty;
}

public class VerificationRow
{
    public ScholarApplication Application { get; set; } = null!;
    public int SubjectCount { get; set; }
    public decimal Gwa { get; set; }
    public string Standing { get; set; } = string.Empty;
    public bool IsVerified { get; set; }
}

public class ReviewViewModel
{
    public ScholarApplication Application { get; set; } = null!;
    public List<TermGrade> Rows { get; set; } = new();
    public decimal Gwa { get; set; }
    public string Standing { get; set; } = string.Empty;
    public bool IsVerified { get; set; }
}

public class ScholarRow
{
    public ScholarApplication Application { get; set; } = null!;
    public decimal? Gwa { get; set; }
    public string Standing { get; set; } = "No grades";
    public string Stipend { get; set; } = "None";
}

public class ScholarListViewModel
{
    public List<ScholarRow> Rows { get; set; } = new();
    public List<ScholarshipProgram> Programs { get; set; } = new();
    public string? Search { get; set; }
    public int? ProgramId { get; set; }
}
