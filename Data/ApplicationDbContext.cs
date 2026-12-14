using KnustHallMaintenance.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace KnustHallMaintenance.Data;

public class ApplicationDbContext
    : IdentityDbContext<ApplicationUser, IdentityRole<int>, int>
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Student> Students
        => Set<Student>();

    public DbSet<Complaint> Complaints
        => Set<Complaint>();

    public DbSet<ComplaintUpdate> ComplaintUpdates
        => Set<ComplaintUpdate>();

    public DbSet<ComplaintPhoto> ComplaintPhotos
        => Set<ComplaintPhoto>();

    public DbSet<ReportLocation> ReportLocations
        => Set<ReportLocation>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ApplicationUser>()
            .HasIndex(u => u.Email)
            .IsUnique();

        modelBuilder.Entity<Student>()
            .HasIndex(s => s.StudentId)
            .IsUnique();

        modelBuilder.Entity<Student>()
            .HasIndex(s => s.Email)
            .IsUnique();

        modelBuilder.Entity<Complaint>()
            .HasOne(c => c.Student)
            .WithMany()
            .HasForeignKey(c => c.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Complaint>()
            .HasOne(c => c.AssignedTo)
            .WithMany(u => u.AssignedComplaints)
            .HasForeignKey(c => c.AssignedToId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Complaint>()
            .HasMany(c => c.Photos)
            .WithOne(p => p.Complaint)
            .HasForeignKey(p => p.ComplaintId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ComplaintUpdate>()
            .HasOne(u => u.Complaint)
            .WithMany(c => c.Updates)
            .HasForeignKey(u => u.ComplaintId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ComplaintUpdate>()
            .HasOne(u => u.UpdatedBy)
            .WithMany()
            .HasForeignKey(u => u.UpdatedById)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<ComplaintUpdate>()
            .HasOne(u => u.StudentAuthor)
            .WithMany()
            .HasForeignKey(u => u.StudentAuthorId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<ComplaintUpdate>()
            .ToTable(t => t.HasCheckConstraint(
                "CK_ComplaintUpdates_SingleAuthor",
                "([UpdatedById] IS NOT NULL AND [StudentAuthorId] IS NULL) OR " +
                "([UpdatedById] IS NULL AND [StudentAuthorId] IS NOT NULL)"));

        modelBuilder.Entity<Complaint>()
            .HasIndex(c => new { c.StudentId, c.DateCreated });

        modelBuilder.Entity<Complaint>()
            .HasIndex(c => new { c.AssignedToId, c.DateCreated });

        modelBuilder.Entity<Complaint>()
            .HasIndex(c => new { c.Hall, c.DateCreated });

        modelBuilder.Entity<ComplaintUpdate>()
            .HasIndex(u => new { u.ComplaintId, u.Timestamp });

        modelBuilder.Entity<ReportLocation>()
            .HasIndex(l => l.Code)
            .IsUnique();

        modelBuilder.Entity<ReportLocation>()
            .HasIndex(l => new { l.Hall, l.Name })
            .IsUnique();

        // Repeat-problem detection groups by place and category.
        modelBuilder.Entity<Complaint>()
            .Property(c => c.RoomNumber)
            .HasMaxLength(100);

        modelBuilder.Entity<Complaint>()
            .HasIndex(c => new { c.Hall, c.RoomNumber, c.Category, c.DateCreated });
    }
}