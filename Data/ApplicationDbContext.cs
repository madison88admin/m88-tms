using Microsoft.EntityFrameworkCore;
using SupervisorValidation.Models;

namespace SupervisorValidation.Data;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    public DbSet<ValidationSubmission> ValidationSubmissions => Set<ValidationSubmission>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ValidationSubmission>(entity =>
        {
            entity.ToTable("validation_submissions", "public");
            entity.HasKey(submission => submission.Id);
            entity.Property(submission => submission.Id).HasColumnName("id");
            entity.Property(submission => submission.UserId).HasColumnName("user_id");
            entity.Property(submission => submission.SupervisorName).HasColumnName("supervisor_name").IsRequired();
            entity.Property(submission => submission.Department).HasColumnName("department").IsRequired();
            entity.Property(submission => submission.Position).HasColumnName("position").IsRequired();
            entity.Property(submission => submission.Headcount).HasColumnName("headcount").HasPrecision(12, 2);
            entity.Property(submission => submission.EmployeeCount).HasColumnName("employee_count");
            entity.Property(submission => submission.StudyDate).HasColumnName("study_date").HasColumnType("date");
            entity.Property(submission => submission.FormData).HasColumnName("form_data").HasColumnType("jsonb").IsRequired();
            entity.Property(submission => submission.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
        });
    }
}
