using ScholarTrack.Models;

namespace ScholarTrack.Services;

public static class GwaService
{
    // Unit-weighted GWA: sum(grade x units) / sum(units), rounded to two decimals.
    public static decimal Calculate(IEnumerable<TermGrade> grades)
    {
        var list = grades.ToList();
        var units = list.Sum(g => g.Units);
        if (units == 0) return 0m;
        return Math.Round(list.Sum(g => g.Units * g.GradeValue) / units, 2, MidpointRounding.AwayFromZero);
    }

    public static Standing StandingFor(decimal gwa, ScholarshipProgram program)
    {
        if (gwa <= program.GoodMaxGwa) return Standing.GoodStanding;
        if (gwa <= program.WarningMaxGwa) return Standing.Warning;
        if (gwa <= program.ProbationMaxGwa) return Standing.Probation;
        return Standing.Terminated;
    }
}
