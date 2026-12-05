using CourseRegistration.Core.Entities;
using CourseRegistration.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CourseRegistration.Tests.Support;

/// <summary>
/// SUP-01: the invariant checker must itself detect each violation, otherwise every test that relies on
/// it would pass vacuously. Corrupt data is written straight to the database, bypassing the services.
/// </summary>
public sealed class InvariantCheckerTests
{
    private static readonly DateTimeOffset Now = TestClock.DefaultStart;

    [Fact]
    public async Task Clean_data_passes()
    {
        await using var db = await SeedAsync(capacity: 2, (offering, _) =>
        [
            Registration.Enroll(offering.Id, 1, Now),
            Registration.Enroll(offering.Id, 2, Now),
            Registration.Waitlist(offering.Id, 3, offering.IssueQueueNumber(), Now),
        ]);

        Assert.Empty(await InvariantChecker.FindViolationsAsync(db));
    }

    [Fact]
    public async Task Detects_I1_enrolled_above_capacity()
    {
        await using var db = await SeedAsync(capacity: 1, (offering, _) =>
            [Registration.Enroll(offering.Id, 1, Now), Registration.Enroll(offering.Id, 2, Now)]);

        Assert.Contains(await InvariantChecker.FindViolationsAsync(db), v => v.StartsWith("I1", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Detects_I2_two_active_registrations_for_one_learner()
    {
        await using var db = await SeedAsync(capacity: 1, (offering, _) =>
            [Registration.Enroll(offering.Id, 1, Now), Registration.Waitlist(offering.Id, 1, offering.IssueQueueNumber(), Now)]);

        Assert.Contains(await InvariantChecker.FindViolationsAsync(db), v => v.StartsWith("I2", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Detects_I4_free_seat_with_a_waitlist()
    {
        await using var db = await SeedAsync(capacity: 2, (offering, _) =>
            [Registration.Enroll(offering.Id, 1, Now), Registration.Waitlist(offering.Id, 2, offering.IssueQueueNumber(), Now)]);

        Assert.Contains(await InvariantChecker.FindViolationsAsync(db), v => v.StartsWith("I4", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Detects_I5_duplicate_queue_numbers()
    {
        await using var db = await SeedAsync(capacity: 1, (offering, _) =>
        [
            Registration.Enroll(offering.Id, 1, Now),
            Registration.Waitlist(offering.Id, 2, 1, Now),
            Registration.Waitlist(offering.Id, 3, 1, Now),
        ]);

        Assert.Contains(await InvariantChecker.FindViolationsAsync(db), v => v.StartsWith("I5", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Detects_I8_duplicate_emails()
    {
        await using var db = await SeedAsync(capacity: 1, (_, context) =>
        {
            context.Learners.Add(Learner.Create("ava@example.test", "Ava", []));
            context.Learners.Add(Learner.Create("AVA@example.test", "Ava again", []));
            return [];
        });

        Assert.Contains(await InvariantChecker.FindViolationsAsync(db), v => v.StartsWith("I8", StringComparison.Ordinal));
    }

    private static async Task<RegistrationDbContext> SeedAsync(int capacity, Func<Offering, RegistrationDbContext, IEnumerable<Registration>> rows)
    {
        var db = new RegistrationDbContext(new DbContextOptionsBuilder<RegistrationDbContext>()
            .UseInMemoryDatabase($"invariants-{Guid.NewGuid():N}")
            .Options);

        var course = Course.Create("CS101", "Intro", []);
        db.Courses.Add(course);
        await db.SaveChangesAsync();
        var offering = Offering.Create(course, "2027-Spring", capacity);
        db.Offerings.Add(offering);
        await db.SaveChangesAsync();

        db.Registrations.AddRange(rows(offering, db));
        await db.SaveChangesAsync();
        return db;
    }
}
