using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Models;

namespace ScholarTrack.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();

        foreach (var role in new[] { AppRoles.Student, AppRoles.Evaluator, AppRoles.Admin })
        {
            if (!await roles.RoleExistsAsync(role)) await roles.CreateAsync(new IdentityRole(role));
        }

        await EnsureUserAsync(users, "student@scholartrack.local", "Student@123", "Student Account", AppRoles.Student, "2026-00123");
        await EnsureUserAsync(users, "evaluator@scholartrack.local", "Evaluator@123", "Evaluator Account", AppRoles.Evaluator, null);
        await EnsureUserAsync(users, "admin@scholartrack.local", "Admin@123", "Administrator", AppRoles.Admin, null);

        if (!await db.Programs.AnyAsync())
        {
            db.Programs.AddRange(
                new ScholarshipProgram { Name = "CHED TES", MaxGwa = 2.50m, AllowedYearLevels = "1,2,3,4", StipendAmount = 5000m, TotalBudget = 500000m },
                new ScholarshipProgram { Name = "CHED TDP", MaxGwa = 2.50m, AllowedYearLevels = "1,2,3,4", StipendAmount = 4000m, TotalBudget = 400000m },
                new ScholarshipProgram { Name = "DOST-SEI", MaxGwa = 1.75m, AllowedCourses = "BSIT", AllowedYearLevels = "1,2,3,4", StipendAmount = 8000m, TotalBudget = 800000m },
                new ScholarshipProgram { Name = "LGU Grant", MaxGwa = 2.75m, AllowedYearLevels = "1,2,3,4", StipendAmount = 3000m, TotalBudget = 250000m });
            await db.SaveChangesAsync();
        }

        if (!await db.RubricCriteria.AnyAsync())
        {
            foreach (var program in await db.Programs.ToListAsync())
            {
                db.RubricCriteria.AddRange(
                    new RubricCriterion { ProgramId = program.ProgramId, Name = "Financial need", Weight = 50 },
                    new RubricCriterion { ProgramId = program.ProgramId, Name = "Academic record", Weight = 30 },
                    new RubricCriterion { ProgramId = program.ProgramId, Name = "Interview", Weight = 20 });
            }
            await db.SaveChangesAsync();
        }
    }

    private static async Task EnsureUserAsync(
        UserManager<ApplicationUser> users, string email, string password, string fullName, string role, string? studentId)
    {
        if (await users.FindByEmailAsync(email) != null) return;

        var user = new ApplicationUser
        {
            UserName = email, Email = email, EmailConfirmed = true, FullName = fullName, StudentId = studentId
        };
        var result = await users.CreateAsync(user, password);
        if (result.Succeeded) await users.AddToRoleAsync(user, role);
    }
}
