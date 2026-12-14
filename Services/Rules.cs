using System.Globalization;
using ScholarTrack.Models;

namespace ScholarTrack.Services;

/// <summary>Unit weighted GWA: Sum(Grade * Units) / Sum(Units). 1.00 is best, 5.00 is worst.</summary>
public static class GwaCalculator
{
    public static decimal Compute(IEnumerable<(decimal Grade, int Units)> subjects)
    {
        decimal weighted = 0m;
        int units = 0;
        foreach (var (grade, u) in subjects)
        {
            weighted += grade * u;
            units += u;
        }
        return units == 0 ? 0m : Math.Round(weighted / units, 2, MidpointRounding.AwayFromZero);
    }

    public static string StandingFor(decimal gwa, decimal goodMax, decimal warningMax, decimal probationMax)
    {
        if (gwa <= goodMax) return Standings.Good;
        if (gwa <= warningMax) return Standings.Warning;
        if (gwa <= probationMax) return Standings.Probation;
        return Standings.Terminated;
    }

    public static string StandingFor(decimal gwa, ScholarshipProgram p)
        => StandingFor(gwa, p.GoodMaxGwa, p.WarningMaxGwa, p.ProbationMaxGwa);
}

public class RuleCheck
{
    public string Name { get; init; } = "";
    public bool Passed { get; init; }
    public string Detail { get; init; } = "";
    public string Value { get; init; } = "";
}

public class EligibilityResult
{
    public List<RuleCheck> Checks { get; } = new();
    public List<string> Reasons { get; } = new();
    public bool IsEligible => Checks.All(c => c.Passed);
    public string Notes => string.Join("; ", Reasons);
}

public static class EligibilityRules
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string[] ParseCourses(string? csv)
        => (csv ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static EligibilityResult Evaluate(ScholarshipProgram p, string? course, int yearLevel, decimal gwa)
    {
        var r = new EligibilityResult();

        // 1. Maximum GWA (lower is better)
        bool gwaOk = gwa <= p.MaxGwa;
        string max = p.MaxGwa.ToString("0.00", Inv);
        string g = gwa.ToString("0.00", Inv);
        r.Checks.Add(new RuleCheck
        {
            Name = "Maximum GWA",
            Passed = gwaOk,
            Detail = gwaOk ? $"Limit {max}" : $"Limit {max} · exceeds by {(gwa - p.MaxGwa).ToString("0.00", Inv)}",
            Value = g
        });
        if (!gwaOk) r.Reasons.Add($"GWA {g} exceeds {max} threshold");

        // 2. Course
        var allowed = ParseCourses(p.AllowedCourses);
        string c = (course ?? "").Trim();
        bool courseOk = allowed.Length == 0 || allowed.Any(a => string.Equals(a, c, StringComparison.OrdinalIgnoreCase));
        r.Checks.Add(new RuleCheck
        {
            Name = "Course",
            Passed = courseOk,
            Detail = allowed.Length == 0 ? "Allowed: Any" : "Allowed: " + string.Join(", ", allowed),
            Value = c.Length == 0 ? "—" : c
        });
        if (!courseOk) r.Reasons.Add($"Course {(c.Length == 0 ? "(none)" : c)} is not allowed (allowed: {string.Join(", ", allowed)})");

        // 3. Year level
        bool yearOk = yearLevel >= p.MinYearLevel && yearLevel <= p.MaxYearLevel;
        r.Checks.Add(new RuleCheck
        {
            Name = "Year level",
            Passed = yearOk,
            Detail = $"Allowed: {p.MinYearLevel} to {p.MaxYearLevel}",
            Value = yearLevel.ToString(Inv)
        });
        if (!yearOk) r.Reasons.Add($"Year level {yearLevel} is outside the allowed range {p.MinYearLevel} to {p.MaxYearLevel}");

        return r;
    }
}

public static class RubricCalculator
{
    /// <summary>Weighted total out of 100: Sum(Score * Weight / 100).</summary>
    public static decimal Total(IEnumerable<(decimal Score, decimal Weight)> items)
        => Math.Round(items.Sum(i => i.Score * i.Weight / 100m), 2, MidpointRounding.AwayFromZero);

    public static bool WeightsValid(IEnumerable<decimal> weights)
    {
        var list = weights.ToList();
        return list.Count == 0 || list.Sum() == 100m;
    }
}

public static class RequirementRules
{
    /// <summary>RequirementStatus is Verified only when every required document is uploaded and verified.</summary>
    public static string Compute(IEnumerable<ApplicationDocument> documents)
    {
        var docs = documents.Where(d => !d.IsDeleted).ToList();
        bool all = DocTypes.Required.All(t => docs.Any(d => d.DocumentType == t && d.IsVerified));
        return all ? RequirementState.Verified : RequirementState.Pending;
    }
}

public record ComplianceResult(bool IsCompliant, string? HoldReason);

public static class StipendCompliance
{
    /// <summary>The term record that governs a payout: the record of that term, otherwise the latest record.</summary>
    public static TermRecord? Governing(IEnumerable<TermRecord> records, string term)
    {
        var list = records.Where(r => !r.IsDeleted).ToList();
        return list.FirstOrDefault(r => string.Equals(r.AcademicTerm, term, StringComparison.OrdinalIgnoreCase))
               ?? list.OrderByDescending(r => r.TermRecordId).FirstOrDefault();
    }

    /// <summary>
    /// A stipend may only be released when RequirementStatus is Verified, the grades are verified
    /// and the standing is Good Standing. Otherwise it is placed On Hold with a reason.
    /// </summary>
    public static ComplianceResult Evaluate(string requirementStatus, TermRecord? governing)
    {
        if (requirementStatus != RequirementState.Verified)
            return new ComplianceResult(false, "Documents unverified");
        if (governing == null || !governing.IsGradeVerified)
            return new ComplianceResult(false, "Grades unverified");
        if (governing.StandingStatus != Standings.Good)
            return new ComplianceResult(false, $"Standing: {governing.StandingStatus}");
        return new ComplianceResult(true, null);
    }
}

public static class AcademicTerms
{
    public static string Current(DateTime now)
    {
        int y = now.Year;
        if (now.Month >= 8) return $"1st Sem {y}-{y + 1}";
        if (now.Month <= 5) return $"2nd Sem {y - 1}-{y}";
        return $"Summer {y}";
    }

    public static string Current() => Current(DateTime.Now);

    public static List<string> Options(DateTime now)
    {
        var list = new List<string>();
        int center = now.Month >= 8 ? now.Year : now.Year - 1;
        for (int y = center - 1; y <= center + 1; y++)
        {
            list.Add($"1st Sem {y}-{y + 1}");
            list.Add($"2nd Sem {y}-{y + 1}");
            list.Add($"Summer {y + 1}");
        }
        return list;
    }

    public static List<string> Options() => Options(DateTime.Now);
}

public static class FileRules
{
    public const long MaxBytes = 5L * 1024 * 1024;
    public static readonly string[] AllowedExtensions = { ".pdf", ".jpg", ".png" };

    /// <summary>Returns an error message, or null when the file name and size are acceptable.</summary>
    public static string? Validate(string? fileName, long length)
    {
        if (string.IsNullOrWhiteSpace(fileName) || length <= 0)
            return "Please choose a file to upload.";
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            return "Only .pdf, .jpg and .png files are allowed.";
        if (length > MaxBytes)
            return "The file is larger than the 5 MB limit.";
        return null;
    }

    public static bool SignatureMatches(string extension, byte[] header)
    {
        switch (extension.ToLowerInvariant())
        {
            case ".pdf":
                return header.Length >= 4 && header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46;
            case ".png":
                return header.Length >= 4 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47;
            case ".jpg":
                return header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
            default:
                return false;
        }
    }

    public static string ContentType(string fileName) => Path.GetExtension(fileName).ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf",
        ".png" => "image/png",
        ".jpg" => "image/jpeg",
        _ => "application/octet-stream"
    };
}
