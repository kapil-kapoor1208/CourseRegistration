using CourseRegistration.Core.Common;
using CourseRegistration.Core.Enums;
using CourseRegistration.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CourseRegistration.Tests.Support;

/// <summary>
/// Checks the registration invariants of DESIGN.md §7 against the stored data (US-7.3). Tests call it
/// after every step that writes, so they prove the state is sound, not just that responses look right.
/// </summary>
/// <remarks>
/// Checked: I1 (enrolled ≤ capacity), I2/I3 (at most one active registration per offering and learner),
/// I4 (a free seat implies an empty waitlist), I5 (waitlisted queue numbers present, positive, unique and
/// below the next ticket, so FIFO positions have no gaps or duplicates) and I8 (unique, normalised emails).
/// </remarks>
public static class InvariantChecker
{
    /// <summary>Returns a message per violated invariant; empty when the data is sound.</summary>
    public static async Task<IReadOnlyList<string>> FindViolationsAsync(RegistrationDbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);
        var violations = new List<string>();

        var offerings = await db.Offerings.AsNoTracking().ToListAsync();
        var registrations = await db.Registrations.AsNoTracking().ToListAsync();
        var emails = await db.Learners.AsNoTracking().Select(l => l.Email).ToListAsync();

        foreach (var offering in offerings)
        {
            var rows = registrations.Where(r => r.OfferingId == offering.Id).ToList();
            var enrolled = rows.Count(r => r.Status == RegistrationStatus.Enrolled);
            var waitlisted = rows.Where(r => r.Status == RegistrationStatus.Waitlisted).ToList();

            if (enrolled > offering.Capacity)
            {
                violations.Add($"I1: offering {offering.Id} has {enrolled} enrolled but capacity {offering.Capacity}.");
            }

            foreach (var duplicate in rows.Where(r => r.IsActive).GroupBy(r => r.LearnerId).Where(g => g.Count() > 1))
            {
                violations.Add($"I2/I3: learner {duplicate.Key} has {duplicate.Count()} active registrations in offering {offering.Id}.");
            }

            if (enrolled < offering.Capacity && waitlisted.Count > 0)
            {
                violations.Add($"I4: offering {offering.Id} has a free seat ({enrolled}/{offering.Capacity}) but {waitlisted.Count} waitlisted.");
            }

            if (waitlisted.Any(r => r.QueueNumber is null or < 1 || r.QueueNumber >= offering.NextQueueNumber))
            {
                violations.Add($"I5: offering {offering.Id} has a waitlisted registration without a valid queue number.");
            }

            if (waitlisted.Select(r => r.QueueNumber).Distinct().Count() != waitlisted.Count)
            {
                violations.Add($"I5: offering {offering.Id} has duplicate waitlist queue numbers (positions would collide).");
            }
        }

        foreach (var duplicate in emails.GroupBy(e => e, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
        {
            violations.Add($"I8: {duplicate.Count()} learners share one email.");
        }

        if (emails.Any(e => e != EmailAddress.Canonicalize(e)))
        {
            violations.Add("I8: a stored email is not normalised (trimmed, lower-case).");
        }

        return violations;
    }

    /// <summary>Fails the test when any invariant is violated.</summary>
    public static async Task AssertAllAsync(RegistrationDbContext db)
    {
        var violations = await FindViolationsAsync(db);
        Assert.True(violations.Count == 0, "Invariant violations:\n" + string.Join("\n", violations));
    }
}
