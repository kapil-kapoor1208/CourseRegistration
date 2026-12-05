using CourseRegistration.Core.Entities;
using CourseRegistration.Core.Enums;
using CourseRegistration.Core.Exceptions;
using CourseRegistration.Core.Results;
using CourseRegistration.Infrastructure.Persistence;
using CourseRegistration.Infrastructure.Repositories;
using CourseRegistration.Service.Concurrency;
using CourseRegistration.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CourseRegistration.Tests.Service;

/// <summary>
/// SVC-CON-01 … SVC-CON-07: AC6. Parallel requests are released together from a barrier, each in its own
/// scope (its own DbContext), like concurrent HTTP requests. Assertions are about counts and invariants,
/// never about timing.
/// </summary>
[Trait("Category", "concurrency")]
public sealed class ConcurrencyTests
{
    [Fact]
    public async Task SVC_CON_01_Fifty_parallel_enrolls_for_ten_seats_never_oversell()
    {
        await using var harness = new ServiceTestHarness();
        await harness.CreateCourseAsync("CS101");
        var offeringId = await harness.CreateOfferingAsync("CS101", capacity: 10);
        var learnerIds = new List<int>();
        for (var i = 0; i < 50; i++)
        {
            learnerIds.Add(await harness.CreateLearnerAsync($"Learner{i:D2}"));
        }

        var results = await ReleaseTogetherAsync(learnerIds.Count, i => harness.Registrations(r => r.EnrollAsync(offeringId, learnerIds[i])));

        Assert.All(results, r => Assert.True(r.IsSuccess));
        Assert.Equal(10, results.Count(r => r.Value.Status == RegistrationStatus.Enrolled));
        Assert.Equal(40, results.Count(r => r.Value.Status == RegistrationStatus.Waitlisted));
        Assert.Equal(Enumerable.Range(1, 40), results.Where(r => r.Value.WaitlistPosition is not null).Select(r => r.Value.WaitlistPosition!.Value).Order());

        var waitlist = await harness.Registrations(r => r.GetWaitlistAsync(offeringId));
        Assert.Equal(Enumerable.Range(1, 40), waitlist.Value.Entries.Select(e => e.Position));
        await harness.AssertInvariantsAsync();
    }

    [Fact]
    public async Task SVC_CON_02_Parallel_duplicate_enrolls_create_one_registration()
    {
        await using var harness = new ServiceTestHarness();
        var s = await StandardScenario.CreateAsync(harness);

        var results = await ReleaseTogetherAsync(10, _ => harness.Registrations(r => r.EnrollAsync(s.OfferingId, s.Ava)));

        Assert.Equal(1, results.Count(r => r.IsSuccess));
        Assert.Equal(9, results.Count(r => r.Error?.Code == ErrorCode.AlreadyEnrolled));
        Assert.Equal([RegistrationStatus.Enrolled], await harness.StatusesAsync(s.OfferingId, s.Ava));
        await harness.AssertInvariantsAsync();
    }

    [Fact]
    public async Task SVC_CON_03_Parallel_repeated_drops_promote_exactly_once()
    {
        await using var harness = new ServiceTestHarness();
        var s = await StandardScenario.CreateAsync(harness, capacity: 1);
        await harness.EnrollAsync(s.OfferingId, s.Ava, RegistrationStatus.Enrolled);
        await harness.EnrollAsync(s.OfferingId, s.Ben, RegistrationStatus.Waitlisted);
        await harness.EnrollAsync(s.OfferingId, s.Cara, RegistrationStatus.Waitlisted);

        var results = await ReleaseTogetherAsync(10, _ => harness.Registrations(r => r.DropAsync(s.OfferingId, s.Ava)));

        var success = Assert.Single(results, r => r.IsSuccess);
        Assert.Equal(s.Ben, success.Value.Promoted?.LearnerId);
        Assert.Equal(9, results.Count(r => r.Error?.Code == ErrorCode.NotRegistered));
        Assert.Equal([s.Cara], await harness.WaitlistAsync(s.OfferingId));
        Assert.Equal([RegistrationStatus.Enrolled], await harness.StatusesAsync(s.OfferingId, s.Ben));
        await harness.AssertInvariantsAsync();
    }

    [Fact]
    public async Task SVC_CON_04_Locks_are_per_offering()
    {
        await using var harness = new ServiceTestHarness();
        var s = await StandardScenario.CreateAsync(harness);
        var otherOffering = await harness.CreateOfferingAsync("CS201", capacity: 2, term: "2027-Autumn");
        var locks = harness.Services.GetRequiredService<OfferingLockProvider>();

        Task<Result<CourseRegistration.Service.Registrations.RegistrationView>> blockedHere;
        using (await locks.AcquireAsync(s.OfferingId))
        {
            var enrollElsewhere = harness.Registrations(r => r.EnrollAsync(otherOffering, s.Ava));
            blockedHere = harness.Registrations(r => r.EnrollAsync(s.OfferingId, s.Ben));

            var completed = await Task.WhenAny(enrollElsewhere, Task.Delay(TimeSpan.FromSeconds(10)));
            Assert.Same(enrollElsewhere, completed);
            Assert.True((await enrollElsewhere).IsSuccess);
            Assert.False(blockedHere.IsCompleted, "An enroll into the locked offering must wait for the lock.");
        }

        // Releasing the lock lets the waiting request finish.
        Assert.True((await blockedHere).IsSuccess);
        await harness.AssertInvariantsAsync();
    }

    [Fact]
    public async Task SVC_CON_05_Parallel_learner_creation_with_one_email_creates_one_learner()
    {
        await using var harness = new ServiceTestHarness();

        var results = await ReleaseTogetherAsync(10, i => harness.Learners(l => l.CreateAsync(new(i % 2 == 0 ? "ava@example.test" : " AVA@example.test", "Ava", []))));

        Assert.Equal(1, results.Count(r => r.IsSuccess));
        Assert.Equal(9, results.Count(r => r.Error?.Code == ErrorCode.LearnerEmailExists));
        await harness.AssertInvariantsAsync();
    }

    [Fact]
    public async Task SVC_CON_06_The_Version_token_rejects_a_stale_write()
    {
        // Two independent units of work load the same offering, as two app instances would.
        await using var harness = new ServiceTestHarness();
        var s = await StandardScenario.CreateAsync(harness);

        await using var scope1 = harness.Services.CreateAsyncScope();
        await using var scope2 = harness.Services.CreateAsyncScope();
        var db1 = scope1.ServiceProvider.GetRequiredService<RegistrationDbContext>();
        var db2 = scope2.ServiceProvider.GetRequiredService<RegistrationDbContext>();
        var offering1 = await db1.Offerings.SingleAsync(o => o.Id == s.OfferingId);
        var offering2 = await db2.Offerings.SingleAsync(o => o.Id == s.OfferingId);

        db1.Registrations.Add(Registration.Enroll(s.OfferingId, s.Ava, harness.Clock.GetUtcNow()));
        offering1.MarkChanged();
        await new EfUnitOfWork(db1).SaveChangesAsync();

        db2.Registrations.Add(Registration.Enroll(s.OfferingId, s.Ben, harness.Clock.GetUtcNow()));
        offering2.MarkChanged();
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => new EfUnitOfWork(db2).SaveChangesAsync());

        // The stale offering update was rejected: the winner's version stands.
        Assert.Equal(1, await harness.Db(db => db.Offerings.Where(o => o.Id == s.OfferingId).Select(o => o.Version).SingleAsync()));
        Assert.Equal([RegistrationStatus.Enrolled], await harness.StatusesAsync(s.OfferingId, s.Ava));

        // Verified provider limitation (DESIGN.md §13 open item): InMemory is not transactional, so the losing
        // save's inserted row is kept. On SQL Server the same SaveChanges is one transaction and stores nothing
        // (optional INF-05 run). Through the services this race cannot occur in one process: the per-offering
        // lock serialises writers. If a future EF version makes InMemory atomic, this assertion will say so.
        Assert.Equal([RegistrationStatus.Enrolled], await harness.StatusesAsync(s.OfferingId, s.Ben));
    }

    [Fact]
    public async Task SVC_CON_07a_A_conflict_is_retried_and_the_operation_succeeds()
    {
        var script = new SaveScript();
        await using var harness = new ServiceTestHarness(ServiceTestHarness.WithScript(script));
        var s = await StandardScenario.CreateAsync(harness);
        script.FailNext(2, () => new ConcurrencyConflictException());
        var savesBefore = script.SaveCalls;

        var result = await harness.Registrations(r => r.EnrollAsync(s.OfferingId, s.Ava));

        Assert.True(result.IsSuccess);
        Assert.Equal(3, script.SaveCalls - savesBefore); // two conflicts, then success
        Assert.Equal([RegistrationStatus.Enrolled], await harness.StatusesAsync(s.OfferingId, s.Ava));
        await harness.AssertInvariantsAsync();
    }

    [Fact]
    public async Task SVC_CON_07b_Conflicts_beyond_the_retry_budget_return_CONCURRENCY_CONFLICT_and_store_nothing()
    {
        var script = new SaveScript();
        await using var harness = new ServiceTestHarness(ServiceTestHarness.WithScript(script));
        var s = await StandardScenario.CreateAsync(harness);
        await harness.EnrollAsync(s.OfferingId, s.Ava, RegistrationStatus.Enrolled);
        await harness.EnrollAsync(s.OfferingId, s.Ben, RegistrationStatus.Enrolled);
        await harness.EnrollAsync(s.OfferingId, s.Cara, RegistrationStatus.Waitlisted);
        var before = await harness.SnapshotAsync(s.OfferingId);
        script.FailNext(ConcurrencyRetry.MaxRetries + 1, () => new ConcurrencyConflictException());
        var savesBefore = script.SaveCalls;

        var result = await harness.Registrations(r => r.DropAsync(s.OfferingId, s.Ava));

        Assert.Equal(ErrorCode.ConcurrencyConflict, result.Error?.Code);
        Assert.Equal(ConcurrencyRetry.MaxRetries + 1, script.SaveCalls - savesBefore);
        Assert.Equal(before, await harness.SnapshotAsync(s.OfferingId));
        await harness.AssertInvariantsAsync();
    }

    [Fact]
    public async Task Mixed_parallel_drops_and_enrolls_keep_the_invariants()
    {
        await using var harness = new ServiceTestHarness();
        await harness.CreateCourseAsync("CS101");
        var offeringId = await harness.CreateOfferingAsync("CS101", capacity: 5);
        var learnerIds = new List<int>();
        for (var i = 0; i < 20; i++)
        {
            learnerIds.Add(await harness.CreateLearnerAsync($"Learner{i:D2}"));
        }

        for (var i = 0; i < 10; i++)
        {
            await harness.Registrations(r => r.EnrollAsync(offeringId, learnerIds[i]));
        }

        // Five enrolled and five waitlisted learners drop while ten new learners enroll.
        var results = await ReleaseTogetherAsync(20, i => i < 10
            ? harness.Registrations(r => r.DropAsync(offeringId, learnerIds[i])).ContinueWith(t => t.Result.IsSuccess, TaskScheduler.Default)
            : harness.Registrations(r => r.EnrollAsync(offeringId, learnerIds[i])).ContinueWith(t => t.Result.IsSuccess, TaskScheduler.Default));

        Assert.All(results, Assert.True);
        var offering = await harness.Catalog(c => c.GetOfferingAsync(offeringId));
        Assert.Equal(5, offering.Value.Seats.EnrolledCount);
        Assert.Equal(5, offering.Value.Seats.WaitlistCount);
        await harness.AssertInvariantsAsync();
    }

    /// <summary>Starts <paramref name="count"/> operations, releases them at the same moment and awaits them all.</summary>
    private static async Task<T[]> ReleaseTogetherAsync<T>(int count, Func<int, Task<T>> operation)
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, count)
            .Select(i => Task.Run(async () =>
            {
                await gate.Task;
                return await operation(i);
            }))
            .ToArray();
        gate.SetResult();
        return await Task.WhenAll(tasks);
    }
}
