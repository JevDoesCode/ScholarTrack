using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ScholarTrack.Models;

namespace ScholarTrack.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<ScholarshipProgram> Programs => Set<ScholarshipProgram>();
    public DbSet<ScholarApplication> Applications => Set<ScholarApplication>();
    public DbSet<ApplicationDocument> Documents => Set<ApplicationDocument>();
    public DbSet<ApplicationComment> Comments => Set<ApplicationComment>();
    public DbSet<TermGrade> TermGrades => Set<TermGrade>();
    public DbSet<Disbursement> Disbursements => Set<Disbursement>();
    public DbSet<BillingStatement> BillingStatements => Set<BillingStatement>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<RubricCriterion> RubricCriteria => Set<RubricCriterion>();
    public DbSet<RubricScore> RubricScores => Set<RubricScore>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Soft delete: deleted rows stay in the database but are hidden from normal queries.
        builder.Entity<ScholarApplication>().HasQueryFilter(a => !a.IsDeleted);
        builder.Entity<ApplicationDocument>().HasQueryFilter(d => !d.IsDeleted && !d.Application!.IsDeleted);
        builder.Entity<ApplicationComment>().HasQueryFilter(c => !c.Application!.IsDeleted);
        builder.Entity<TermGrade>().HasQueryFilter(g => !g.IsDeleted && !g.Application!.IsDeleted);
        builder.Entity<Disbursement>().HasQueryFilter(d => !d.IsDeleted && !d.Application!.IsDeleted);
        builder.Entity<BillingStatement>().HasQueryFilter(b => !b.IsDeleted);
        builder.Entity<RubricScore>().HasQueryFilter(s => !s.Application!.IsDeleted);

        builder.Entity<ScholarApplication>().Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
        builder.Entity<Disbursement>().Property(d => d.PaymentStatus).HasConversion<string>().HasMaxLength(20);
        builder.Entity<BillingStatement>().Property(b => b.Status).HasConversion<string>().HasMaxLength(20);

        builder.Entity<ScholarApplication>()
            .HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<ScholarApplication>()
            .HasOne(a => a.Program).WithMany().HasForeignKey(a => a.ProgramId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Disbursement>()
            .HasOne(d => d.Program).WithMany().HasForeignKey(d => d.ProgramId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Disbursement>()
            .HasOne(d => d.Application).WithMany(a => a.Disbursements).HasForeignKey(d => d.ApplicationId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Disbursement>()
            .HasOne(d => d.Billing).WithMany(b => b.Disbursements).HasForeignKey(d => d.BillingId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<BillingStatement>()
            .HasOne(b => b.Program).WithMany().HasForeignKey(b => b.ProgramId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<RubricScore>()
            .HasOne<RubricCriterion>().WithMany().HasForeignKey(s => s.CriterionId).OnDelete(DeleteBehavior.Restrict);
    }
}
