using ScholarTrack.Models;

namespace ScholarTrack.ViewModels;

// Search, filter, sort and paging state shared by the Applications and Scholars lists.
public class ApplicationListViewModel
{
    public static readonly Dictionary<string, string> SortOptions = new()
    {
        ["name"] = "Name (A to Z)",
        ["name_desc"] = "Name (Z to A)",
        ["year"] = "Year level",
        ["newest"] = "Newest first"
    };

    public List<ScholarApplication> Items { get; set; } = new();
    public List<ScholarshipProgram> Programs { get; set; } = new();

    public string? Search { get; set; }
    public int? ProgramId { get; set; }
    public ApplicationStatus? Status { get; set; }
    public AllowanceStatus? Allowance { get; set; }
    public string Sort { get; set; } = "name";

    public int Page { get; set; } = 1;
    public int PageSize { get; set; }
    public int PageCount { get; set; } = 1;
    public int TotalCount { get; set; }
    public int OverallCount { get; set; }

    public bool HasFilters =>
        !string.IsNullOrWhiteSpace(Search) || ProgramId.HasValue || Status.HasValue || Allowance.HasValue;

    public int FirstItem => TotalCount == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int LastItem => Math.Min(Page * PageSize, TotalCount);

    public Dictionary<string, string> RouteValues(int page)
    {
        var values = new Dictionary<string, string> { ["page"] = page.ToString() };
        if (!string.IsNullOrWhiteSpace(Search)) values["search"] = Search;
        if (ProgramId.HasValue) values["programId"] = ProgramId.Value.ToString();
        if (Status.HasValue) values["status"] = Status.Value.ToString();
        if (Allowance.HasValue) values["allowance"] = Allowance.Value.ToString();
        if (Sort != "name") values["sort"] = Sort;
        return values;
    }
}
