using ScholarTrack.Models;

namespace ScholarTrack.ViewModels;

public class GradeRowInput
{
    public string? SubjectCode { get; set; }
    public int? Units { get; set; }
    public decimal? Grade { get; set; }
}

public class GradesViewModel
{
    public ScholarApplication Application { get; set; } = new();
    public string Term { get; set; } = string.Empty;
    public List<GradeRowInput> Rows { get; set; } = new();
    public decimal Gwa { get; set; }
    public int UnitsTotal { get; set; }
    public bool HasGrades { get; set; }
    public string StandingLabel { get; set; } = string.Empty;
    public bool IsVerified { get; set; }
    public List<ApplicationDocument> Proofs { get; set; } = new();
}

public class VerificationRow
{
    public ScholarApplication Application { get; set; } = new();
    public decimal Gwa { get; set; }
    public string StandingLabel { get; set; } = string.Empty;
    public bool HasGrades { get; set; }
    public bool IsVerified { get; set; }
    public bool HasProof { get; set; }
}

public class StipendHubViewModel
{
    public string Term { get; set; } = string.Empty;
    public List<Disbursement> Items { get; set; } = new();
    public List<ScholarshipProgram> Programs { get; set; } = new();
}

public class UnbilledRow
{
    public int ProgramId { get; set; }
    public string ProgramName { get; set; } = string.Empty;
    public string Term { get; set; } = string.Empty;
    public int Count { get; set; }
    public decimal Total { get; set; }
}

public class BillingIndexViewModel
{
    public List<BillingStatement> Statements { get; set; } = new();
    public List<UnbilledRow> Unbilled { get; set; } = new();
    public List<ScholarshipProgram> Programs { get; set; } = new();
}
