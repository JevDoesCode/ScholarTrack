using System.ComponentModel.DataAnnotations;
using ScholarTrack.Models;

namespace ScholarTrack.ViewModels;

public class CriterionRow
{
    public int CriterionId { get; set; }
    public string? Name { get; set; }
    public decimal? Weight { get; set; }
}

public class ProgramFormVM
{
    public int ProgramId { get; set; }

    [Required(ErrorMessage = "Enter the program name."), StringLength(100)]
    public string? Name { get; set; }

    public decimal MaxGwa { get; set; } = 2.50m;
    public string? AllowedCourses { get; set; }
    public int MinYearLevel { get; set; } = 1;
    public int MaxYearLevel { get; set; } = 4;

    public decimal GoodMaxGwa { get; set; } = 2.00m;
    public decimal WarningMaxGwa { get; set; } = 2.50m;
    public decimal ProbationMaxGwa { get; set; } = 3.00m;

    public decimal DefaultStipend { get; set; }
    public decimal TotalBudget { get; set; }

    // Read-only, maintained by the system.
    public decimal AllocatedAmount { get; set; }
    public decimal DisbursedAmount { get; set; }
    public decimal RemainingBudget => TotalBudget - DisbursedAmount;

    public List<CriterionRow> Criteria { get; set; } = new();

    public static ProgramFormVM From(ScholarshipProgram p) => new()
    {
        ProgramId = p.ProgramId,
        Name = p.Name,
        MaxGwa = p.MaxGwa,
        AllowedCourses = p.AllowedCourses,
        MinYearLevel = p.MinYearLevel,
        MaxYearLevel = p.MaxYearLevel,
        GoodMaxGwa = p.GoodMaxGwa,
        WarningMaxGwa = p.WarningMaxGwa,
        ProbationMaxGwa = p.ProbationMaxGwa,
        DefaultStipend = p.DefaultStipend,
        TotalBudget = p.TotalBudget,
        AllocatedAmount = p.AllocatedAmount,
        DisbursedAmount = p.DisbursedAmount,
        Criteria = p.Criteria.OrderBy(c => c.CriterionId)
            .Select(c => new CriterionRow { CriterionId = c.CriterionId, Name = c.Name, Weight = c.Weight }).ToList()
    };
}

public class ProgramsVM
{
    public List<ScholarshipProgram> Programs { get; init; } = new();
    public ProgramFormVM Form { get; init; } = new();
    public bool IsNew => Form.ProgramId == 0;
}

// ---------- Users ----------

public class UserRow
{
    public string Id { get; init; } = "";
    public string FullName { get; init; } = "";
    public string Email { get; init; } = "";
    public string Role { get; init; } = "";
    public string? StudentId { get; init; }
    public DateTime CreatedAt { get; init; }
}

public class CreateUserVM
{
    [Required(ErrorMessage = "Enter the full name."), StringLength(150)]
    public string? FullName { get; set; }

    [Required(ErrorMessage = "Enter an email."), EmailAddress(ErrorMessage = "Enter a valid email address.")]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Choose a role.")]
    public string? Role { get; set; } = RoleNames.Evaluator;

    [Required(ErrorMessage = "Enter a temporary password.")]
    public string? Password { get; set; }
}

public class UsersVM
{
    public Helpers.PagedList<UserRow> Rows { get; init; } = new();
    public int All { get; init; }
    public int Students { get; init; }
    public int Evaluators { get; init; }
    public int Admins { get; init; }
    public string? Role { get; init; }
    public string? Q { get; init; }
    public CreateUserVM Form { get; init; } = new();
}

public class EditUserVM
{
    public string Id { get; set; } = "";

    [Required(ErrorMessage = "Enter the full name."), StringLength(150)]
    public string? FullName { get; set; }

    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Choose a role.")]
    public string? Role { get; set; }

    public string? StudentId { get; set; }

    /// <summary>Leave empty to keep the current password.</summary>
    public string? NewPassword { get; set; }

    public bool IsSelf { get; set; }
}
