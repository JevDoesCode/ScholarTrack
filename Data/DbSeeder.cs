using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Models;

namespace ScholarTrack.Data;

/// <summary>
/// First-run seed: the three roles, one Admin, one Evaluator, one Student and the four scholarship programs.
/// It only ever ADDS what is missing. It never deletes, resets or overwrites existing data.
/// </summary>
public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();

        foreach (var role in RoleNames.All)
            if (!await roles.RoleExistsAsync(role)) await roles.CreateAsync(new IdentityRole(role));

        await EnsureUserAsync(users, "admin@scholartrack.local", "Admin@123", "ScholarTrack Admin", RoleNames.Admin);
        await EnsureUserAsync(users, "evaluator@scholartrack.local", "Evaluator@123", "ScholarTrack Evaluator", RoleNames.Evaluator);
        await EnsureUserAsync(users, "student@scholartrack.local", "Student@123", "ScholarTrack Student", RoleNames.Student);

        // Programs are seeded only into a database that has never had any (deleted ones count too).
        if (!await db.Programs.IgnoreQueryFilters().AnyAsync())
        {
            // name, max GWA, allowed courses, total budget, default stipend
            var defs = new (string Name, decimal MaxGwa, string Courses, decimal Budget, decimal Stipend)[]
            {
                ("CHED TES",  2.50m, "",     500000m, 5000m),
                ("CHED TDP",  2.50m, "",     400000m, 4000m),
                ("DOST-SEI",  1.75m, "BSIT", 800000m, 8000m),
                ("LGU Grant", 2.75m, "",     250000m, 5000m),
            };
            foreach (var d in defs)
            {
                db.Programs.Add(new ScholarshipProgram
                {
                    Name = d.Name, MaxGwa = d.MaxGwa, AllowedCourses = d.Courses,
                    MinYearLevel = 1, MaxYearLevel = 4,
                    GoodMaxGwa = 2.00m, WarningMaxGwa = 2.50m, ProbationMaxGwa = 3.00m,
                    TotalBudget = d.Budget, DefaultStipend = d.Stipend,
                    Criteria =
                    {
                        new RubricCriterion { Name = "Financial need", Weight = 50 },
                        new RubricCriterion { Name = "Academic record", Weight = 30 },
                        new RubricCriterion { Name = "Interview", Weight = 20 },
                    }
                });
            }
            await db.SaveChangesAsync();
        }
    }

    private static async Task EnsureUserAsync(UserManager<ApplicationUser> users, string email, string password, string fullName, string role)
    {
        if (await users.FindByEmailAsync(email) != null) return;
        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, FullName = fullName, CreatedAt = DateTime.UtcNow };
        var result = await users.CreateAsync(user, password);
        if (result.Succeeded) await users.AddToRoleAsync(user, role);
    }
}
