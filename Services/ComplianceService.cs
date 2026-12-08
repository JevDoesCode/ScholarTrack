using ScholarTrack.Models;

namespace ScholarTrack.Services;

public static class ComplianceService
{
    // The reasons a stipend must be held. An empty list means the scholar is compliant.
    public static List<string> HoldReasons(ScholarApplication app, ScholarshipProgram program, IReadOnlyCollection<TermGrade> termGrades)
    {
        var reasons = new List<string>();

        var verified = app.Documents.Where(d => d.IsVerified).Select(d => d.DocumentType).ToHashSet();
        if (ScholarOptions.RequiredDocuments.Any(r => !verified.Contains(r))) reasons.Add("Requirements unverified");

        if (termGrades.Count == 0)
        {
            reasons.Add("No grades submitted");
        }
        else
        {
            if (termGrades.Any(g => !g.IsGradeVerified)) reasons.Add("Grades unverified");
            var standing = GwaService.StandingFor(GwaService.Calculate(termGrades), program);
            if (standing != Standing.GoodStanding) reasons.Add("Standing: " + standing.Label());
        }
        return reasons;
    }
}
