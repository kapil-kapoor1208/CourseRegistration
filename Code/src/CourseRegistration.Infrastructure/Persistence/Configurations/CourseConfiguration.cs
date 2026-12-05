using CourseRegistration.Core.Common;
using CourseRegistration.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CourseRegistration.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="Course"/> and its prerequisite rows.</summary>
internal sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("Course");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Code).IsRequired().HasMaxLength(CourseCode.MaxLength);
        builder.Property(c => c.Title).IsRequired().HasMaxLength(200);
        builder.HasIndex(c => c.Code).IsUnique();
        builder.Ignore(c => c.PrerequisiteCodes);

        builder.HasMany(c => c.Prerequisites)
            .WithOne()
            .HasForeignKey(p => p.CourseId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(c => c.Prerequisites).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>Maps <see cref="CoursePrerequisite"/>: one row per (course, prerequisite code).</summary>
internal sealed class CoursePrerequisiteConfiguration : IEntityTypeConfiguration<CoursePrerequisite>
{
    public void Configure(EntityTypeBuilder<CoursePrerequisite> builder)
    {
        builder.ToTable("CoursePrerequisite");
        builder.HasKey(p => new { p.CourseId, p.PrerequisiteCode });
        builder.Property(p => p.PrerequisiteCode).IsRequired().HasMaxLength(CourseCode.MaxLength);
    }
}
