using System.ComponentModel.DataAnnotations;

namespace ScholarTrack.ViewModels;

public class ApplicationInputModel
{
    public int ApplicationId { get; set; }

    [Required(ErrorMessage = "Choose a program.")]
    [Display(Name = "Program")]
    public int ProgramId { get; set; }

    [Required, StringLength(30)]
    [Display(Name = "Student ID")]
    public string StudentId { get; set; } = string.Empty;

    [Required, StringLength(50)]
    public string Course { get; set; } = string.Empty;

    [Range(1, 5, ErrorMessage = "Year level must be from 1 to 5.")]
    [Display(Name = "Year level")]
    public int YearLevel { get; set; } = 1;

    [Range(typeof(decimal), "1", "5", ErrorMessage = "GWA must be from 1.00 to 5.00.")]
    public decimal Gwa { get; set; } = 2.00m;
}

public class ProgramInputModel
{
    public int ProgramId { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Range(typeof(decimal), "1", "5", ErrorMessage = "Maximum GWA must be from 1.00 to 5.00.")]
    [Display(Name = "Maximum GWA to qualify")]
    public decimal MaxGwa { get; set; }

    [StringLength(200)]
    [Display(Name = "Allowed courses (comma-separated, blank for any)")]
    public string? AllowedCourses { get; set; }

    [StringLength(50)]
    [Display(Name = "Allowed year levels (for example 1,2,3,4)")]
    public string? AllowedYearLevels { get; set; }

    [Range(typeof(decimal), "1", "5", ErrorMessage = "Cut-offs must be from 1.00 to 5.00.")]
    [Display(Name = "Good Standing up to GWA")]
    public decimal GoodMaxGwa { get; set; }

    [Range(typeof(decimal), "1", "5", ErrorMessage = "Cut-offs must be from 1.00 to 5.00.")]
    [Display(Name = "Warning up to GWA")]
    public decimal WarningMaxGwa { get; set; }

    [Range(typeof(decimal), "1", "5", ErrorMessage = "Cut-offs must be from 1.00 to 5.00.")]
    [Display(Name = "Probation up to GWA")]
    public decimal ProbationMaxGwa { get; set; }

    [Range(typeof(decimal), "0", "100000000", ErrorMessage = "Enter an amount of zero or more.")]
    [Display(Name = "Stipend per scholar per term")]
    public decimal StipendAmount { get; set; }

    [Range(typeof(decimal), "0", "1000000000", ErrorMessage = "Enter an amount of zero or more.")]
    [Display(Name = "Total budget")]
    public decimal TotalBudget { get; set; }
}

public class CreateUserViewModel
{
    [Required, StringLength(100)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required]
    public string Role { get; set; } = "Evaluator";
}

public class UserRowViewModel
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? StudentId { get; set; }
    public string Role { get; set; } = string.Empty;
}
