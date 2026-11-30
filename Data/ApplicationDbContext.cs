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

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Soft delete: deleted rows stay in the database but are hidden from normal queries.
        builder.Entity<ScholarApplication>().HasQueryFilter(a => !a.IsDeleted);
        builder.Entity<ApplicationDocument>().HasQueryFilter(d => !d.IsDeleted && !d.Application!.IsDeleted);
        builder.Entity<ApplicationComment>().HasQueryFilter(c => !c.Application!.IsDeleted);

        builder.Entity<ScholarApplication>().Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
        builder.Entity<ScholarApplication>().Property(a => a.Allowance).HasConversion<string>().HasMaxLength(20);

        builder.Entity<ScholarApplication>()
            .HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<ScholarApplication>()
            .HasOne(a => a.Program).WithMany().HasForeignKey(a => a.ProgramId).OnDelete(DeleteBehavior.Restrict);
    }
}
