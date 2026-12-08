using System.Globalization;
using ScholarTrack.Models;

namespace ScholarTrack.Services;

public static class EligibilityService
{
    // Returns the reasons an application breaks the program rules. Empty means eligible.
    public static List<string> Evaluate(ScholarApplication application, ScholarshipProgram program)
    {
        var reasons = new List<string>();

        if (application.Gwa > program.MaxGwa)
        {
            reasons.Add($"GWA {Format(application.Gwa)} exceeds {Format(program.MaxGwa)} threshold");
        }

        var courses = Split(program.AllowedCourses);
        if (courses.Count > 0 && !courses.Contains(application.Course.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            reasons.Add($"Course {application.Course} is not allowed (allowed: {string.Join(", ", courses)})");
        }

        var years = Split(program.AllowedYearLevels);
        if (years.Count > 0 && !years.Contains(application.YearLevel.ToString(CultureInfo.InvariantCulture)))
        {
            reasons.Add($"Year level {application.YearLevel} is not allowed");
        }

        return reasons;
    }

    private static string Format(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    private static List<string> Split(string? value) =>
        (value ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
}
