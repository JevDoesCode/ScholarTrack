using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Models;

namespace ScholarTrack.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<ScholarshipProgram> Programs => Set<ScholarshipProgram>();
    public DbSet<RubricCriterion> RubricCriteria => Set<RubricCriterion>();
    public DbSet<ScholarApplication> Applications => Set<ScholarApplication>();
    public DbSet<ApplicationDocument> Documents => Set<ApplicationDocument>();
    public DbSet<RubricScore> RubricScores => Set<RubricScore>();
    public DbSet<ApplicationComment> Comments => Set<ApplicationComment>();
    public DbSet<TermRecord> TermRecords => Set<TermRecord>();
    public DbSet<TermGrade> TermGrades => Set<TermGrade>();
    public DbSet<Disbursement> Disbursements => Set<Disbursement>();
    public DbSet<BillingStatement> BillingStatements => Set<BillingStatement>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Announcement> Announcements => Set<Announcement>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<ApplicationUser>(e =>
        {
            e.HasIndex(u => u.StudentId);
        });

        b.Entity<ScholarshipProgram>(e =>
        {
            e.Property(p => p.MaxGwa).HasPrecision(3, 2);
            e.Property(p => p.GoodMaxGwa).HasPrecision(3, 2);
            e.Property(p => p.WarningMaxGwa).HasPrecision(3, 2);
            e.Property(p => p.ProbationMaxGwa).HasPrecision(3, 2);
            e.Property(p => p.TotalBudget).HasPrecision(18, 2);
            e.Property(p => p.AllocatedAmount).HasPrecision(18, 2);
            e.Property(p => p.DisbursedAmount).HasPrecision(18, 2);
            e.Property(p => p.DefaultStipend).HasPrecision(18, 2);
            e.HasQueryFilter(p => !p.IsDeleted);
        });

        b.Entity<RubricCriterion>(e =>
        {
            e.Property(c => c.Weight).HasPrecision(5, 2);
            e.HasOne(c => c.Program).WithMany(p => p.Criteria).HasForeignKey(c => c.ProgramId);
            e.HasQueryFilter(c => !c.IsDeleted);
        });

        b.Entity<ScholarApplication>(e =>
        {
            e.Property(a => a.Gwa).HasPrecision(3, 2);
            e.Property(a => a.RubricScore).HasPrecision(5, 2);
            e.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId);
            e.HasOne(a => a.Program).WithMany().HasForeignKey(a => a.ProgramId);
            e.HasIndex(a => a.Status);
            e.HasQueryFilter(a => !a.IsDeleted);
        });

        b.Entity<ApplicationDocument>(e =>
        {
            e.HasOne(d => d.Application).WithMany(a => a.Documents).HasForeignKey(d => d.ApplicationId);
            e.HasQueryFilter(d => !d.IsDeleted);
        });

        b.Entity<RubricScore>(e =>
        {
            e.Property(s => s.Score).HasPrecision(5, 2);
            e.HasOne(s => s.Application).WithMany(a => a.RubricScores).HasForeignKey(s => s.ApplicationId);
            e.HasOne(s => s.Criterion).WithMany().HasForeignKey(s => s.CriterionId);
            e.HasIndex(s => new { s.ApplicationId, s.CriterionId }).IsUnique();
        });

        b.Entity<ApplicationComment>(e =>
        {
            e.HasOne(c => c.Application).WithMany(a => a.Comments).HasForeignKey(c => c.ApplicationId);
            e.HasOne(c => c.User).WithMany().HasForeignKey(c => c.UserId);
        });

        b.Entity<TermRecord>(e =>
        {
            e.Property(t => t.ComputedGwa).HasPrecision(3, 2);
            e.HasOne(t => t.Application).WithMany(a => a.TermRecords).HasForeignKey(t => t.ApplicationId);
            e.HasQueryFilter(t => !t.IsDeleted);
        });

        b.Entity<TermGrade>(e =>
        {
            e.Property(g => g.GradeValue).HasPrecision(3, 2);
            e.HasOne(g => g.TermRecord).WithMany(t => t.Grades).HasForeignKey(g => g.TermRecordId);
            e.HasQueryFilter(g => !g.IsDeleted);
        });

        b.Entity<Disbursement>(e =>
        {
            e.Property(d => d.Amount).HasPrecision(18, 2);
            e.HasOne(d => d.Application).WithMany(a => a.Disbursements).HasForeignKey(d => d.ApplicationId);
            e.HasOne(d => d.Program).WithMany().HasForeignKey(d => d.ProgramId);
            e.HasOne(d => d.Billing).WithMany(s => s.Disbursements).HasForeignKey(d => d.BillingId);
            e.HasIndex(d => d.PaymentStatus);
            e.HasQueryFilter(d => !d.IsDeleted);
        });

        b.Entity<BillingStatement>(e =>
        {
            e.Property(s => s.TotalAmount).HasPrecision(18, 2);
            e.HasOne(s => s.Program).WithMany().HasForeignKey(s => s.ProgramId);
            e.HasQueryFilter(s => !s.IsDeleted);
        });

        b.Entity<Notification>(e =>
        {
            e.HasOne(n => n.User).WithMany().HasForeignKey(n => n.UserId);
            e.HasIndex(n => new { n.UserId, n.IsRead });
            e.HasIndex(n => new { n.UserId, n.DedupeKey }).IsUnique().HasFilter("[DedupeKey] IS NOT NULL");
        });

        b.Entity<Announcement>(e =>
        {
            e.HasQueryFilter(a => !a.IsDeleted);
        });

        // Records are soft deleted, never cascaded. Avoids SQL Server multiple cascade paths.
        var ownNamespace = typeof(ScholarApplication).Namespace;
        foreach (var fk in b.Model.GetEntityTypes()
                     .Where(t => t.ClrType.Namespace == ownNamespace)
                     .SelectMany(t => t.GetForeignKeys()))
        {
            fk.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }
}
