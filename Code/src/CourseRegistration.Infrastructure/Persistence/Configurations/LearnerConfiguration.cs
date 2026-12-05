using CourseRegistration.Core.Common;
using CourseRegistration.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CourseRegistration.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="Learner"/>, including the unique email index (invariant I8).</summary>
internal sealed class LearnerConfiguration : IEntityTypeConfiguration<Learner>
{
    public void Configure(EntityTypeBuilder<Learner> builder)
    {
        builder.ToTable("Learner");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Email).IsRequired().HasMaxLength(EmailAddress.MaxLength);
        builder.Property(l => l.DisplayName).IsRequired().HasMaxLength(Learner.DisplayNameMaxLength);

        // Unique on SQL Server (InMemory does not enforce indexes). The column stores the normalised,
        // lower-case value, so uniqueness is case-insensitive whatever the collation.
        builder.HasIndex(l => l.Email).IsUnique();
        builder.Ignore(l => l.CompletedCourseCodes);

        builder.HasMany(l => l.CompletedCourses)
            .WithOne()
            .HasForeignKey(c => c.LearnerId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(l => l.CompletedCourses).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Maps <see cref="LearnerCompletedCourse"/>: one row per (learner, course code).</summary>
internal sealed class LearnerCompletedCourseConfiguration : IEntityTypeConfiguration<LearnerCompletedCourse>
{
    public void Configure(EntityTypeBuilder<LearnerCompletedCourse> builder)
    {
        builder.ToTable("LearnerCompletedCourse");
        builder.HasKey(c => new { c.LearnerId, c.CourseCode });
        builder.Property(c => c.CourseCode).IsRequired().HasMaxLength(CourseCode.MaxLength);
    }
}
