using CourseRegistration.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CourseRegistration.Infrastructure.Persistence.Configurations;

/// <summary>Maps <see cref="Offering"/>, including its concurrency token and capacity constraint.</summary>
internal sealed class OfferingConfiguration : IEntityTypeConfiguration<Offering>
{
    /// <summary>Name of the SQL Server check constraint that bounds capacity.</summary>
    public const string CapacityCheckName = "CK_Offering_Capacity";

    public void Configure(EntityTypeBuilder<Offering> builder)
    {
        // CHECK constraint: SQL Server only (InMemory ignores it); a backstop for A9.
        builder.ToTable("Offering", table => table.HasCheckConstraint(
            CapacityCheckName,
            $"[Capacity] BETWEEN {Offering.MinCapacity} AND {Offering.MaxCapacity}"));

        builder.HasKey(o => o.Id);
        builder.Property(o => o.Term).IsRequired().HasMaxLength(Offering.TermMaxLength);
        builder.Property(o => o.Capacity).IsRequired();
        builder.Property(o => o.NextQueueNumber).IsRequired();

        // Application-managed optimistic concurrency token (D-019): every enroll and drop increments it,
        // so a writer holding a stale copy fails on save. Not a SQL rowversion, so it behaves the same
        // on InMemory and SQL Server.
        builder.Property(o => o.Version).IsRequired().IsConcurrencyToken();

        builder.HasOne(o => o.Course)
            .WithMany()
            .HasForeignKey(o => o.CourseId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
