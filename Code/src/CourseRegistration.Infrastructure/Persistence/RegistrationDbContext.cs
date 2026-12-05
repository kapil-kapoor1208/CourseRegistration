using CourseRegistration.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace CourseRegistration.Infrastructure.Persistence;

/// <summary>
/// The EF Core context for the registration data. The provider (InMemory or SQL Server) is chosen by
/// <see cref="DependencyInjection.InfrastructureServiceCollectionExtensions.AddInfrastructure"/>.
/// </summary>
/// <remarks>
/// The mapping lives in <c>Configurations/</c>, one class per entity. The rules do not rely on
/// provider-specific behaviour; the SQL Server-only constraints are a backstop (DESIGN.md §3.3, §9).
/// </remarks>
public sealed class RegistrationDbContext(DbContextOptions<RegistrationDbContext> options) : DbContext(options)
{
    /// <summary>Courses in the catalog.</summary>
    public DbSet<Course> Courses => Set<Course>();

    /// <summary>Prerequisite rows of courses.</summary>
    public DbSet<CoursePrerequisite> CoursePrerequisites => Set<CoursePrerequisite>();

    /// <summary>Offerings of courses.</summary>
    public DbSet<Offering> Offerings => Set<Offering>();

    /// <summary>Learners.</summary>
    public DbSet<Learner> Learners => Set<Learner>();

    /// <summary>Completed-course rows of learners.</summary>
    public DbSet<LearnerCompletedCourse> LearnerCompletedCourses => Set<LearnerCompletedCourse>();

    /// <summary>Registrations: enrollments, waitlist entries and their history.</summary>
    public DbSet<Registration> Registrations => Set<Registration>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RegistrationDbContext).Assembly);
    }
}
