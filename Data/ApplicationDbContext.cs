using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using CoursePlatform.Models;

namespace CoursePlatform.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Category> Categories { get; set; }
    public DbSet<Course> Courses { get; set; }
    public DbSet<Lesson> Lessons { get; set; }
    public DbSet<Enrollment> Enrollments { get; set; }
    public DbSet<LessonProgress> LessonProgresses { get; set; }

 protected override void OnModelCreating(ModelBuilder builder)
{
    base.OnModelCreating(builder);

    builder.Entity<ApplicationUser>(entity =>
    {
        entity.Property(u => u.FirstName).HasMaxLength(100);
        entity.Property(u => u.LastName).HasMaxLength(100);
        entity.Property(u => u.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

        entity.HasIndex(u => u.NormalizedEmail)
            .HasDatabaseName("EmailIndex")
            .HasFilter("[NormalizedEmail] IS NOT NULL")
            .IsUnique();
    });

    builder.Entity<Category>(entity =>
    {
        entity.Property(c => c.Name).HasMaxLength(100);
        entity.HasIndex(c => c.Name).IsUnique();
    });

    builder.Entity<Course>(entity =>
    {
        entity.ToTable("Courses", t =>
            t.HasCheckConstraint("CK_Courses_Price_NonNegative", "[Price] >= 0"));

        entity.Property(c => c.Title).HasMaxLength(200);
        entity.Property(c => c.CoverImageUrl).HasMaxLength(500);
        entity.Property(c => c.Price).HasPrecision(18, 2);
        entity.Property(c => c.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

        entity.HasOne(c => c.Category)
            .WithMany(cat => cat.Courses)
            .HasForeignKey(c => c.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(c => c.Teacher)
            .WithMany(u => u.CreatedCourses)
            .HasForeignKey(c => c.TeacherId)
            .OnDelete(DeleteBehavior.Restrict);
    });

    builder.Entity<Lesson>(entity =>
    {
        entity.ToTable("Lessons", t =>
            t.HasCheckConstraint("CK_Lessons_Order_Positive", "[Order] >= 1"));

        entity.Property(l => l.Title).HasMaxLength(200);
        entity.Property(l => l.VideoUrl).HasMaxLength(500);

        entity.HasIndex(l => new { l.CourseId, l.Order }).IsUnique();

        entity.HasOne(l => l.Course)
            .WithMany(c => c.Lessons)
            .HasForeignKey(l => l.CourseId)
            .OnDelete(DeleteBehavior.Cascade);
    });

    builder.Entity<Enrollment>(entity =>
    {
        entity.Property(e => e.EnrolledAt).HasDefaultValueSql("GETUTCDATE()");

        entity.HasIndex(e => new { e.StudentId, e.CourseId }).IsUnique();

        entity.HasOne(e => e.Student)
            .WithMany(u => u.Enrollments)
            .HasForeignKey(e => e.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(e => e.Course)
            .WithMany(c => c.Enrollments)
            .HasForeignKey(e => e.CourseId)
            .OnDelete(DeleteBehavior.Restrict);
    });

    builder.Entity<LessonProgress>(entity =>
    {
        entity.HasIndex(lp => new { lp.StudentId, lp.LessonId }).IsUnique();

        entity.HasOne(lp => lp.Student)
            .WithMany()
            .HasForeignKey(lp => lp.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(lp => lp.Lesson)
            .WithMany()
            .HasForeignKey(lp => lp.LessonId)
            .OnDelete(DeleteBehavior.Cascade);
    });
}


}