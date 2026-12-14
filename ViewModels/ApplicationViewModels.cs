using ScholarTrack.Models;

namespace ScholarTrack.ViewModels;

public class ProgramOption
{
    public int ProgramId { get; init; }
    public string Name { get; init; } = "";
    public decimal MaxGwa { get; init; }
    public string Courses { get; init; } = "";
    public int MinYear { get; init; }
    public int MaxYear { get; init; }
}

public class AppFormVM
{
    public int? ApplicationId { get; set; }
    public int ProgramId { get; set; }
    public string StudentId { get; set; } = "";
    public string Course { get; set; } = "";
    public int YearLevel { get; set; } = 1;
    public decimal? Gwa { get; set; }

    // Not posted back: refilled on every render.
    public string Status { get; set; } = AppStatus.Draft;
    public List<ProgramOption> Programs { get; set; } = new();
    public ApplicationDocument? CorDoc { get; set; }
    public ApplicationDocument? GradeSlipDoc { get; set; }

    public int DocCount => (CorDoc != null ? 1 : 0) + (GradeSlipDoc != null ? 1 : 0);

    /// <summary>0 program, 1 academic details, 2 documents, 3 review.</summary>
    public int Step
    {
        get
        {
            if (ProgramId <= 0) return 0;
            if (string.IsNullOrWhiteSpace(Course) || Gwa == null) return 1;
            if (DocCount < 2) return 2;
            return 3;
        }
    }
}

public class MyApplicationsVM
{
    public List<ScholarApplication> Items { get; init; } = new();
    public Dictionary<string, int> Counts { get; init; } = new();
    public int Total { get; init; }
    public string? Status { get; init; }
}

public class AllAppRow
{
    public int ApplicationId { get; init; }
    public string Name { get; init; } = "";
    public string StudentId { get; init; } = "";
    public string Program { get; init; } = "";
    public decimal Gwa { get; init; }
    public string Status { get; init; } = "";
    public bool IsEligible { get; init; }
    public decimal? RubricScore { get; init; }
    public bool IsDeleted { get; init; }
}

public class AllApplicationsVM
{
    public Helpers.PagedList<AllAppRow> Rows { get; init; } = new();
    public Dictionary<string, int> Counts { get; init; } = new();
    public int Total { get; init; }
    public int DeletedCount { get; init; }
    public string? Status { get; init; }
    public bool ShowDeleted { get; init; }
    public int? ProgramId { get; init; }
    public string? Q { get; init; }
    public List<ScholarshipProgram> Programs { get; init; } = new();
}

public class ReviewQueueVM
{
    public Helpers.PagedList<QueueRow> Rows { get; init; } = new();
    public int All { get; init; }
    public int Submitted { get; init; }
    public int UnderReview { get; init; }
    public int Ineligible { get; init; }
    public string Filter { get; init; } = "all";
    public string? Q { get; init; }
}

public class ReviewCaseVM
{
    public ScholarApplication App { get; init; } = null!;
    public Services.EligibilityResult Eligibility { get; init; } = null!;
    public Dictionary<int, decimal> Scores { get; init; } = new();
    public decimal? Total { get; init; }
}
