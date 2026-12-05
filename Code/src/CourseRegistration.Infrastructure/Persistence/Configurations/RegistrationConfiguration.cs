using CourseRegistration.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CourseRegistration.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="Registration"/>, with the waitlist index and the one-active-row backstop.</summary>
internal sealed class RegistrationConfiguration : IEntityTypeConfiguration<Registration>
{
    /// <summary>Name of the filtered unique index: one active registration per (offering, learner).</summary>
    public const string OneActiveRegistrationIndexName = "UX_Registration_Offering_Learner_Active";

    /// <summary>Name of the index used to read an offering's waitlist in FIFO order.</summary>
    public const string WaitlistIndexName = "IX_Registration_Offering_Status_Queue";

    public void Configure(EntityTypeBuilder<Registration> builder)
    {
        builder.ToTable("Registration");
        builder.HasKey(r => r.Id);

        // Stored as text so the data and the filtered index below are readable.
        builder.Property(r => r.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.StatusReason).HasMaxLength(Registration.StatusReasonMaxLength);
        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.StatusChangedAt).IsRequired();
        builder.Ignore(r => r.IsActive);

        builder.HasOne<Offering>()
            .WithMany()
            .HasForeignKey(r => r.OfferingId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.Learner)
            .WithMany()
            .HasForeignKey(r => r.LearnerId)
            .OnDelete(DeleteBehavior.Restrict);

        // Waitlist head lookup and FIFO ordering (I5).
        builder.HasIndex(r => new { r.OfferingId, r.Status, r.QueueNumber })
            .HasDatabaseName(WaitlistIndexName);

        // SQL Server only: at most one active registration per (offering, learner) (I2, I3). The
        // application enforces this under the offering lock; the index is defence in depth.
        builder.HasIndex(r => new { r.OfferingId, r.LearnerId })
            .IsUnique()
            .HasFilter("[Status] IN (N'Enrolled', N'Waitlisted')")
            .HasDatabaseName(OneActiveRegistrationIndexName);
    }
}
