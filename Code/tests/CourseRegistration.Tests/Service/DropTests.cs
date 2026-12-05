using CourseRegistration.Core.Entities;
using CourseRegistration.Core.Enums;
using CourseRegistration.Core.Results;
using CourseRegistration.Service.Registrations;
using CourseRegistration.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace CourseRegistration.Tests.Service;

/// <summary>SVC-DRP-01 … SVC-DRP-06: <see cref="IRegistrationService.DropAsync"/> and promotion (AC3, AC4, AC5).</summary>
public sealed class DropTests : IAsyncLifetime
{
    private readonly SaveScript _saves = new();
    private ServiceTestHarness _harness = null!;
    private StandardScenario _s = null!;

    public async Task InitializeAsync()
    {
        _harness = new ServiceTestHarness(ServiceTestHarness.WithScript(_saves));
        _s = await StandardScenario.CreateAsync(_harness);
        await _harness.EnrollAsync(_s.OfferingId, _s.Ava, RegistrationStatus.Enrolled);
        await _harness.EnrollAsync(_s.OfferingId, _s.Ben, RegistrationStatus.Enrolled);
    }

    public async Task DisposeAsync()
    {
        await _harness.AssertInvariantsAsync();
        await _harness.DisposeAsync();
    }

    [Fact]
    public async Task SVC_DRP_01_Drop_with_an_empty_waitlist_opens_a_seat()
    {
        var result = await _harness.Registrations(r => r.DropAsync(_s.OfferingId, _s.Ava));

        Assert.True(result.IsSuccess);
        Assert.Equal(RegistrationStatus.Enrolled, result.Value.PreviousStatus);
        Assert.Equal(RegistrationStatus.Dropped, result.Value.NewStatus);
        Assert.Null(result.Value.Promoted);
        Assert.Empty(result.Value.Skipped);
        Assert.Equal(1, result.Value.Seats.SeatsAvailable);
        Assert.Equal(1, result.Value.Seats.EnrolledCount);
    }

    [Fact]
    public async Task SVC_DRP_02_Drop_promotes_the_head_and_the_queue_moves_up()
    {
        await WaitlistAsync(_s.Cara, _s.Dev, _s.Eli);

        var result = await _harness.Registrations(r => r.DropAsync(_s.OfferingId, _s.Ava));

        Assert.Equal(_s.Cara, result.Value.Promoted?.LearnerId);
        Assert.Empty(result.Value.Skipped);
        Assert.Equal(new(2, 2, 2, 0), result.Value.Seats);
        Assert.Equal([_s.Dev, _s.Eli], await _harness.WaitlistAsync(_s.OfferingId));

        var cara = await _harness.Registrations(r => r.GetActiveAsync(_s.OfferingId, _s.Cara));
        Assert.Equal(RegistrationStatus.Enrolled, cara.Value.Status);
        Assert.Equal(Registration.PromotedFromWaitlistReason, cara.Value.StatusReason);
        Assert.Equal(result.Value.Promoted!.RegistrationId, cara.Value.Id);
    }

    [Fact]
    public async Task SVC_DRP_03_Ineligible_head_is_skipped_removed_and_persisted()
    {
        await WaitlistAsync(_s.Cara, _s.Dev, _s.Eli);
        Assert.True((await _harness.Learners(l => l.ReplaceCompletedCoursesAsync(_s.Cara, []))).IsSuccess);

        var result = await _harness.Registrations(r => r.DropAsync(_s.OfferingId, _s.Ava));

        var skipped = Assert.Single(result.Value.Skipped);
        Assert.Equal(_s.Cara, skipped.LearnerId);
        Assert.Equal(RegistrationService.PrerequisitesNotMetReason, skipped.Reason);
        Assert.Equal(["CS101"], skipped.MissingPrerequisites);
        Assert.Equal(_s.Dev, result.Value.Promoted?.LearnerId);
        Assert.Equal([_s.Eli], await _harness.WaitlistAsync(_s.OfferingId));

        var stored = await _harness.Db(db => db.Registrations.AsNoTracking().SingleAsync(r => r.Id == skipped.RegistrationId));
        Assert.Equal(RegistrationStatus.RemovedIneligible, stored.Status);
        Assert.Contains("CS101", stored.StatusReason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SVC_DRP_04_A_waitlisted_learner_leaves_without_any_promotion()
    {
        await WaitlistAsync(_s.Cara, _s.Dev);

        var result = await _harness.Registrations(r => r.DropAsync(_s.OfferingId, _s.Cara));

        Assert.Equal(RegistrationStatus.Waitlisted, result.Value.PreviousStatus);
        Assert.Equal(RegistrationStatus.LeftWaitlist, result.Value.NewStatus);
        Assert.Null(result.Value.Promoted);
        Assert.Equal(new(2, 2, 1, 0), result.Value.Seats);
        Assert.Equal([_s.Dev], await _harness.WaitlistAsync(_s.OfferingId));
        Assert.Equal(1, (await _harness.Registrations(r => r.GetActiveAsync(_s.OfferingId, _s.Dev))).Value.WaitlistPosition);
    }

    [Fact]
    public async Task SVC_DRP_05_Repeat_drop_or_never_registered_is_NOT_REGISTERED_and_changes_nothing()
    {
        await WaitlistAsync(_s.Cara, _s.Dev);
        Assert.True((await _harness.Registrations(r => r.DropAsync(_s.OfferingId, _s.Ava))).IsSuccess); // promotes Cara
        var before = await _harness.SnapshotAsync(_s.OfferingId);
        var savesBefore = _saves.SaveCalls;

        var repeat = await _harness.Registrations(r => r.DropAsync(_s.OfferingId, _s.Ava));
        var never = await _harness.Registrations(r => r.DropAsync(_s.OfferingId, _s.Eli));
        var unknownOffering = await _harness.Registrations(r => r.DropAsync(99999, _s.Ava));
        var unknownLearner = await _harness.Registrations(r => r.DropAsync(_s.OfferingId, 99999));

        Assert.Equal(ErrorCode.NotRegistered, repeat.Error?.Code);
        Assert.Equal(ErrorCode.NotRegistered, never.Error?.Code);
        Assert.Equal(ErrorCode.OfferingNotFound, unknownOffering.Error?.Code);
        Assert.Equal(ErrorCode.LearnerNotFound, unknownLearner.Error?.Code);
        Assert.Equal(before, await _harness.SnapshotAsync(_s.OfferingId));
        Assert.Equal(savesBefore, _saves.SaveCalls);
        Assert.Equal([_s.Dev], await _harness.WaitlistAsync(_s.OfferingId)); // no second promotion
    }

    [Fact]
    public async Task SVC_DRP_06_A_failed_save_leaves_no_partial_state()
    {
        await WaitlistAsync(_s.Cara);
        var before = await _harness.SnapshotAsync(_s.OfferingId);
        _saves.FailNext(1, () => new InvalidOperationException("Simulated storage failure."));

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => _harness.Registrations(r => r.DropAsync(_s.OfferingId, _s.Ava)));

        Assert.Equal("Simulated storage failure.", failure.Message);
        Assert.Equal(before, await _harness.SnapshotAsync(_s.OfferingId));
        Assert.Equal([RegistrationStatus.Enrolled], await _harness.StatusesAsync(_s.OfferingId, _s.Ava));
        Assert.Equal([RegistrationStatus.Waitlisted], await _harness.StatusesAsync(_s.OfferingId, _s.Cara));
    }

    [Fact]
    public async Task Several_ineligible_learners_are_skipped_in_one_drop_and_the_seat_stays_open_if_nobody_is_eligible()
    {
        await WaitlistAsync(_s.Cara, _s.Dev);
        Assert.True((await _harness.Learners(l => l.ReplaceCompletedCoursesAsync(_s.Cara, []))).IsSuccess);
        Assert.True((await _harness.Learners(l => l.ReplaceCompletedCoursesAsync(_s.Dev, []))).IsSuccess);

        var result = await _harness.Registrations(r => r.DropAsync(_s.OfferingId, _s.Ava));

        Assert.Equal([_s.Cara, _s.Dev], result.Value.Skipped.Select(s => s.LearnerId));
        Assert.Null(result.Value.Promoted);
        Assert.Equal(new(2, 1, 0, 1), result.Value.Seats);
    }

    [Fact]
    public async Task Roster_includes_history_with_reasons_in_status_order()
    {
        await WaitlistAsync(_s.Cara, _s.Dev);
        Assert.True((await _harness.Learners(l => l.ReplaceCompletedCoursesAsync(_s.Cara, []))).IsSuccess);
        Assert.True((await _harness.Registrations(r => r.DropAsync(_s.OfferingId, _s.Ava))).IsSuccess);

        var roster = await _harness.Registrations(r => r.ListAsync(_s.OfferingId, status: null));
        var removedOnly = await _harness.Registrations(r => r.ListAsync(_s.OfferingId, RegistrationStatus.RemovedIneligible));

        Assert.Equal(
            [RegistrationStatus.Enrolled, RegistrationStatus.Enrolled, RegistrationStatus.Dropped, RegistrationStatus.RemovedIneligible],
            roster.Value.Select(r => r.Status));
        Assert.Equal(_s.Cara, Assert.Single(removedOnly.Value).LearnerId);
        Assert.NotNull(removedOnly.Value[0].StatusReason);
    }

    private async Task WaitlistAsync(params int[] learnerIds)
    {
        foreach (var learnerId in learnerIds)
        {
            await _harness.EnrollAsync(_s.OfferingId, learnerId, RegistrationStatus.Waitlisted);
        }
    }
}
