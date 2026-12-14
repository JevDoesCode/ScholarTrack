using ScholarTrack.Models;

namespace ScholarTrack.ViewModels;

public class SubjectRow
{
    public string? SubjectCode { get; set; }
    public int Units { get; set; } = 3;
    public decimal? Grade { get; set; }
}

public class GwaVM
{
    // ----- posted by the form -----
    public int ApplicationId { get; set; }
    public string Term { get; set; } = "";
    public List<SubjectRow> Rows { get; set; } = new();

    // ----- display only, refilled on every render -----
    public List<ScholarApplication> ApprovedApps { get; set; } = new();
    public ScholarApplication? App { get; set; }
    public List<string> TermOptions { get; set; } = new();
    public List<TermRecord> History { get; set; } = new();
    public TermRecord? Record { get; set; }
    public decimal Gwa { get; set; }
    public int Units { get; set; }
    public string StandingName { get; set; } = "";
    public decimal? Cumulative { get; set; }
    public int TermNumber { get; set; }
    public bool Locked => Record?.IsGradeVerified == true;
}
