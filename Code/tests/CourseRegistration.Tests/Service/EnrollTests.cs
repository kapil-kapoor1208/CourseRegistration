using CourseRegistration.Core.Enums;
using CourseRegistration.Core.Results;
using CourseRegistration.Service.Registrations;
using CourseRegistration.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace CourseRegistration.Tests.Service;

/// <summary>SVC-ENR-01 … SVC-ENR-07: <see cref="IRegistrationService.EnrollAsync"/> on InMemory (AC1, AC2, AC4, AC5).</summary>
public sealed class EnrollTests : IAsyncLifetime
{
    private readonly SaveScript _saves = new();
    private ServiceTestHarness _harness = null!;
    private StandardScenario _s = null!;

    public async Task InitializeAsync()
    {
        _harness = new ServiceTestHarness(ServiceTestHarness.WithScript(_saves));
        _s = await StandardScenario.CreateAsync(_harness);
    }

    public async Task DisposeAsync()
    {
        await _harness.AssertInvariantsAsync();
        await _harness.DisposeAsync();
    }

    [Fact]
    public async Task SVC_ENR_01_Seat_free_and_eligible_enrolls_with_one_save_and_a_version_bump()
    {
        var savesBefore = _saves.SaveCalls;

        var registration = await _harness.EnrollAsync(_s.OfferingId, _s.Ava, RegistrationStatus.Enrolled);

        Assert.Null(registration.WaitlistPosition);
        Assert.Equal(1, _saves.SaveCalls - savesBefore);
        Assert.Equal(1, await _harness.Db(db => db.Offerings.Where(o => o.Id == _s.OfferingId).Select(o => o.Version).SingleAsync()));
        var offering = await _harness.Catalog(c => c.GetOfferingAsync(_s.OfferingId));
        Assert.Equal(1, offering.Value.Seats.EnrolledCount);
        Assert.Equal(1, offering.Value.Seats.SeatsAvailable);
    }

    [Fact]
    public async Task SVC_ENR_02_Full_and_eligible_joins_the_waitlist_in_FIFO_order()
    {
        await _harness.EnrollAsync(_s.OfferingId, _s.Ava, RegistrationStatus.Enrolled);
        await _harness.EnrollAsync(_s.OfferingId, _s.Ben, RegistrationStatus.Enrolled);

        var cara = await _harness.EnrollAsync(_s.OfferingId, _s.Cara, RegistrationStatus.Waitlisted);
        var dev = await _harness.EnrollAsync(_s.OfferingId, _s.Dev, RegistrationStatus.Waitlisted);

        Assert.Equal(1, cara.WaitlistPosition);
        Assert.Equal(2, dev.WaitlistPosition);
        Assert.Equal(1, await _harness.Db(db => db.Registrations.Where(r => r.Id == cara.Id).Select(r => r.QueueNumber).SingleAsync()));
        Assert.Equal([_s.Cara, _s.Dev], await _harness.WaitlistAsync(_s.OfferingId));
    }

    [Fact]
    public async Task SVC_ENR_03_Duplicate_while_enrolled_returns_the_current_registration_and_writes_nothing()
    {
        var existing = await _harness.EnrollAsync(_s.OfferingId, _s.Ava, RegistrationStatus.Enrolled);
        var before = await _harness.SnapshotAsync(_s.OfferingId);
        var savesBefore = _saves.SaveCalls;

        var result = await _harness.Registrations(r => r.EnrollAsync(_s.OfferingId, _s.Ava));

        Assert.Equal(ErrorCode.AlreadyEnrolled, result.Error?.Code);
        Assert.Equal(existing.Id, Assert.IsType<RegistrationView>(result.Error!.CurrentState).Id);
        Assert.Equal(before, await _harness.SnapshotAsync(_s.OfferingId));
        Assert.Equal(savesBefore, _saves.SaveCalls);
    }

    [Fact]
    public async Task SVC_ENR_04_Duplicate_while_waitlisted_keeps_the_position_and_writes_nothing()
    {
        await _harness.EnrollAsync(_s.OfferingId, _s.Ava, RegistrationStatus.Enrolled);
        await _harness.EnrollAsync(_s.OfferingId, _s.Ben, RegistrationStatus.Enrolled);
        await _harness.EnrollAsync(_s.OfferingId, _s.Cara, RegistrationStatus.Waitlisted);
        var before = await _harness.SnapshotAsync(_s.OfferingId);
        var savesBefore = _saves.SaveCalls;

        var result = await _harness.Registrations(r => r.EnrollAsync(_s.OfferingId, _s.Cara));

        Assert.Equal(ErrorCode.AlreadyWaitlisted, result.Error?.Code);
        Assert.Equal(1, Assert.IsType<RegistrationView>(result.Error!.CurrentState).WaitlistPosition);
        Assert.Equal(before, await _harness.SnapshotAsync(_s.OfferingId));
        Assert.Equal(savesBefore, _saves.SaveCalls);
    }

    [Fact]
    public async Task SVC_ENR_05_Missing_prerequisites_are_rejected_with_seats_free_and_when_full()
    {
        // Seat free.
        var withSeat = await _harness.Registrations(r => r.EnrollAsync(_s.OfferingId, _s.Zed));
        Assert.Equal(ErrorCode.PrerequisitesNotMet, withSeat.Error?.Code);
        Assert.Equal(["CS101"], withSeat.Error!.MissingPrerequisites!);
        Assert.Empty(await _harness.StatusesAsync(_s.OfferingId, _s.Zed));

        // Full: still rejected, and never waitlisted (D-016).
        await _harness.EnrollAsync(_s.OfferingId, _s.Ava, RegistrationStatus.Enrolled);
        await _harness.EnrollAsync(_s.OfferingId, _s.Ben, RegistrationStatus.Enrolled);
        var before = await _harness.SnapshotAsync(_s.OfferingId);

        var whenFull = await _harness.Registrations(r => r.EnrollAsync(_s.OfferingId, _s.Zed));

        Assert.Equal(ErrorCode.PrerequisitesNotMet, whenFull.Error?.Code);
        Assert.Empty(await _harness.StatusesAsync(_s.OfferingId, _s.Zed));
        Assert.Equal(before, await _harness.SnapshotAsync(_s.OfferingId));
    }

    [Fact]
    public async Task SVC_ENR_06_Unknown_offering_or_learner_is_reported_and_changes_nothing()
    {
        var before = await _harness.SnapshotAsync(_s.OfferingId);

        var unknownOffering = await _harness.Registrations(r => r.EnrollAsync(99999, _s.Ava));
        var unknownLearner = await _harness.Registrations(r => r.EnrollAsync(_s.OfferingId, 99999));
        var invalidIds = await _harness.Registrations(r => r.EnrollAsync(0, -5));

        Assert.Equal(ErrorCode.OfferingNotFound, unknownOffering.Error?.Code);
        Assert.Equal(ErrorCode.LearnerNotFound, unknownLearner.Error?.Code);
        Assert.Equal(ErrorCode.ValidationFailed, invalidIds.Error?.Code);
        Assert.Equal(["learnerId", "offeringId"], invalidIds.Error!.ValidationErrors!.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(before, await _harness.SnapshotAsync(_s.OfferingId));
    }

    [Fact]
    public async Task SVC_ENR_07_Re_registration_after_leaving_creates_a_new_row_under_the_normal_rules()
    {
        // Ava drops; Cara leaves the waitlist; Dev is removed as ineligible.
        await _harness.EnrollAsync(_s.OfferingId, _s.Ava, RegistrationStatus.Enrolled);
        await _harness.EnrollAsync(_s.OfferingId, _s.Ben, RegistrationStatus.Enrolled);
        await _harness.EnrollAsync(_s.OfferingId, _s.Dev, RegistrationStatus.Waitlisted);
        await _harness.EnrollAsync(_s.OfferingId, _s.Cara, RegistrationStatus.Waitlisted);
        Assert.True((await _harness.Registrations(r => r.DropAsync(_s.OfferingId, _s.Cara))).IsSuccess);
        Assert.True((await _harness.Learners(l => l.ReplaceCompletedCoursesAsync(_s.Dev, []))).IsSuccess);
        var drop = await _harness.Registrations(r => r.DropAsync(_s.OfferingId, _s.Ava));
        Assert.Equal(_s.Dev, Assert.Single(drop.Value.Skipped).LearnerId);

        // Each comes back: Ava and Cara get the free seat and the back of the queue; Dev must regain eligibility first.
        await _harness.EnrollAsync(_s.OfferingId, _s.Ava, RegistrationStatus.Enrolled);
        await _harness.EnrollAsync(_s.OfferingId, _s.Cara, RegistrationStatus.Waitlisted);
        Assert.True((await _harness.Learners(l => l.ReplaceCompletedCoursesAsync(_s.Dev, ["CS101"]))).IsSuccess);
        var devAgain = await _harness.EnrollAsync(_s.OfferingId, _s.Dev, RegistrationStatus.Waitlisted);

        Assert.Equal(2, devAgain.WaitlistPosition); // behind Cara
        Assert.Equal([RegistrationStatus.Dropped, RegistrationStatus.Enrolled], await _harness.StatusesAsync(_s.OfferingId, _s.Ava));
        Assert.Equal([RegistrationStatus.LeftWaitlist, RegistrationStatus.Waitlisted], await _harness.StatusesAsync(_s.OfferingId, _s.Cara));
        Assert.Equal([RegistrationStatus.RemovedIneligible, RegistrationStatus.Waitlisted], await _harness.StatusesAsync(_s.OfferingId, _s.Dev));
    }
}
