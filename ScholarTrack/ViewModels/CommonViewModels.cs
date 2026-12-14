using ScholarTrack.Models;

namespace ScholarTrack.ViewModels;

public class StandingScaleVM
{
    public decimal Good { get; init; } = 2.00m;
    public decimal Warning { get; init; } = 2.50m;
    public decimal Probation { get; init; } = 3.00m;
    public decimal? Gwa { get; init; }

    public static StandingScaleVM For(ScholarshipProgram? p, decimal? gwa) => p == null
        ? new StandingScaleVM { Gwa = gwa }
        : new StandingScaleVM { Good = p.GoodMaxGwa, Warning = p.WarningMaxGwa, Probation = p.ProbationMaxGwa, Gwa = gwa };
}

/// <summary>Four-step progress line: Draft, Submitted, Under review, Decision.</summary>
public class StepperVM
{
    public string[] Labels { get; init; } = { "Draft", "Submitted", "Under review", "Decision" };

    /// <summary>Index of the current step. Equal to Labels.Length when everything is complete.</summary>
    public int Current { get; init; }

    public static StepperVM ForStatus(string status) => new()
    {
        Current = status switch
        {
            AppStatus.Draft => 0,
            AppStatus.Submitted => 1,
            AppStatus.UnderReview => 2,
            AppStatus.NeedsRevision => 2,
            AppStatus.Approved => 4,
            AppStatus.Rejected => 4,
            _ => 0
        }
    };
}
