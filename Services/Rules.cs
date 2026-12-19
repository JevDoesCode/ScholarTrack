using ScholarTrack.Models;

namespace ScholarTrack.Services;

public static class GwaService
{
    // Unit-weighted GWA: sum(grade x units) / sum(units).
    public static decimal Calculate(IEnumerable<TermGrade> grades)
    {
        var list = grades.ToList();
        var units = list.Sum(g => g.Units);
        return units == 0 ? 0m : Math.Round(list.Sum(g => g.GradeValue * g.Units) / units, 2);
    }

    public static string Standing(decimal gwa, ScholarshipProgram p) =>
        gwa <= p.GoodMaxGwa ? "Good Standing"
        : gwa <= p.WarningMaxGwa ? "Warning"
        : gwa <= p.ProbationMaxGwa ? "Probation"
        : "Terminated";
}

public static class EligibilityService
{
    public static List<string> Check(ScholarApplication app, ScholarshipProgram p)
    {
        var reasons = new List<string>();
        if (app.Gwa > p.MaxGwa) reasons.Add($"GWA {app.Gwa:0.00} exceeds the {p.MaxGwa:0.00} limit");

        var courses = p.AllowedCourses.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (!courses.Contains("Any", StringComparer.OrdinalIgnoreCase) && !courses.Contains(app.Course, StringComparer.OrdinalIgnoreCase))
            reasons.Add($"Course {app.Course} is not allowed (allowed: {p.AllowedCourses})");

        if (app.YearLevel < 1 || app.YearLevel > 4) reasons.Add("Year level must be 1 to 4");
        return reasons;
    }
}

public static class ComplianceService
{
    // A stipend can be released only when documents and grades are verified and standing is Good.
    public static List<string> HoldReasons(ScholarApplication app, ScholarshipProgram program, List<TermGrade> grades)
    {
        var reasons = new List<string>();
        var docsOk = ScholarOptions.RequiredDocs.All(t => app.Documents.Any(d => d.DocumentType == t && d.IsVerified));
        if (!docsOk) reasons.Add("documents unverified");

        if (grades.Count == 0) reasons.Add("no grades encoded");
        else
        {
            if (!grades.All(g => g.IsVerified)) reasons.Add("grades unverified");
            var standing = GwaService.Standing(GwaService.Calculate(grades), program);
            if (standing != "Good Standing") reasons.Add($"standing: {standing}");
        }
        return reasons;
    }
}

public static class FileStorage
{
    private static readonly string[] Allowed = { ".pdf", ".jpg", ".png" };

    public static async Task<(string? Error, string Stored, string Original)> SaveAsync(IFormFile? file, string contentRoot)
    {
        if (file == null || file.Length == 0) return ("Choose a file to upload.", "", "");
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!Allowed.Contains(ext)) return ($"{file.FileName} was rejected. Only .pdf, .jpg and .png files are allowed.", "", "");
        if (file.Length > ScholarOptions.MaxFileBytes) return ($"{file.FileName} was rejected. The limit is 5 MB.", "", "");

        var folder = Path.Combine(contentRoot, "Uploads");
        Directory.CreateDirectory(folder);
        var stored = Guid.NewGuid().ToString("N") + ext;
        await using var stream = File.Create(Path.Combine(folder, stored));
        await file.CopyToAsync(stream);
        return (null, stored, Path.GetFileName(file.FileName));
    }
}
