using CourseRegistration.Core.Entities;
using CourseRegistration.Core.Enums;
using CourseRegistration.Core.Exceptions;
using CourseRegistration.Tests.Support;

namespace CourseRegistration.Tests.Core;

/// <summary>UT-REG-01 … UT-REG-03 and UT-OFF-01, UT-OFF-02: entity behaviour and the lifecycle of DESIGN.md §4.1.</summary>
public sealed class EntityTests
{
    private static readonly DateTimeOffset Created = TestClock.DefaultStart;
    private static readonly DateTimeOffset Later = TestClock.DefaultStart.AddMinutes(5);

    [Fact]
    public void UT_REG_01_Valid_transitions_reach_the_expected_status()
    {
        Assert.Equal(RegistrationStatus.Enrolled, Registration.Enroll(1, 1, Created).Status);
        Assert.Equal(RegistrationStatus.Waitlisted, Registration.Waitlist(1, 1, 1, Created).Status);

        var promoted = Registration.Waitlist(1, 1, 1, Created);
        promoted.Promote(Later);
        Assert.Equal(RegistrationStatus.Enrolled, promoted.Status);

        var dropped = Registration.Enroll(1, 1, Created);
        dropped.Drop(Later);
        Assert.Equal(RegistrationStatus.Dropped, dropped.Status);

        var left = Registration.Waitlist(1, 1, 1, Created);
        left.LeaveWaitlist(Later);
        Assert.Equal(RegistrationStatus.LeftWaitlist, left.Status);

        var removed = Registration.Waitlist(1, 1, 1, Created);
        removed.RemoveIneligible(["CS101"], Later);
        Assert.Equal(RegistrationStatus.RemovedIneligible, removed.Status);
    }

    public static TheoryData<string, Func<Registration>, Action<Registration>> InvalidTransitions => new()
    {
        { "Drop on Waitlisted", () => Registration.Waitlist(1, 1, 1, Created), r => r.Drop(Later) },
        { "Promote on Enrolled", () => Registration.Enroll(1, 1, Created), r => r.Promote(Later) },
        { "LeaveWaitlist on Enrolled", () => Registration.Enroll(1, 1, Created), r => r.LeaveWaitlist(Later) },
        { "RemoveIneligible on Enrolled", () => Registration.Enroll(1, 1, Created), r => r.RemoveIneligible(["CS101"], Later) },
        { "Drop on Dropped", Dropped, r => r.Drop(Later) },
        { "Promote on Dropped", Dropped, r => r.Promote(Later) },
        { "Promote on LeftWaitlist", LeftWaitlist, r => r.Promote(Later) },
        { "LeaveWaitlist on LeftWaitlist", LeftWaitlist, r => r.LeaveWaitlist(Later) },
        { "Promote on RemovedIneligible", RemovedIneligible, r => r.Promote(Later) },
        { "Drop on RemovedIneligible", RemovedIneligible, r => r.Drop(Later) },
    };

    [Theory]
    [MemberData(nameof(InvalidTransitions))]
    public void UT_REG_02_Invalid_transitions_are_rejected_and_change_nothing(string name, Func<Registration> create, Action<Registration> transition)
    {
        ArgumentNullException.ThrowIfNull(create);
        var registration = create();
        var before = (registration.Status, registration.StatusReason, registration.StatusChangedAt);

        Assert.Throws<InvalidRegistrationTransitionException>(() => transition(registration));
        Assert.True(before == (registration.Status, registration.StatusReason, registration.StatusChangedAt), name);
    }

    [Fact]
    public void UT_REG_03_Transitions_record_a_reason_and_the_time()
    {
        var promoted = Registration.Waitlist(1, 1, 1, Created);
        promoted.Promote(Later);
        Assert.Equal(Registration.PromotedFromWaitlistReason, promoted.StatusReason);
        Assert.Equal(Later, promoted.StatusChangedAt);
        Assert.Equal(Created, promoted.CreatedAt);
        Assert.Equal(1, promoted.QueueNumber); // kept as history

        var removed = Registration.Waitlist(1, 2, 2, Created);
        removed.RemoveIneligible(["CS101", "MA101"], Later);
        Assert.Contains("CS101", removed.StatusReason, StringComparison.Ordinal);
        Assert.Contains("MA101", removed.StatusReason, StringComparison.Ordinal);
        Assert.Equal(Later, removed.StatusChangedAt);
    }

    [Fact]
    public void RemoveIneligible_requires_at_least_one_missing_code() =>
        Assert.Throws<ArgumentException>(() => Registration.Waitlist(1, 1, 1, Created).RemoveIneligible([], Later));

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void UT_OFF_01_HasFreeSeat_at_the_capacity_boundary(int enrolled, bool expected)
    {
        var offering = Offering.Create(Course.Create("CS201", "Data Structures", []), "2027-Spring", capacity: 2);

        Assert.Equal(expected, offering.HasFreeSeat(enrolled));
        Assert.Equal(Math.Max(0, 2 - enrolled), offering.SeatsAvailable(enrolled));
    }

    [Fact]
    public void UT_OFF_02_Queue_numbers_are_monotonic_from_one()
    {
        var offering = Offering.Create(Course.Create("CS201", "Data Structures", []), "2027-Spring", capacity: 2);

        Assert.Equal([1L, 2L, 3L], [offering.IssueQueueNumber(), offering.IssueQueueNumber(), offering.IssueQueueNumber()]);
        Assert.Equal(4, offering.NextQueueNumber);
    }

    [Fact]
    public void New_offering_starts_at_version_zero_and_MarkChanged_increments_it()
    {
        var offering = Offering.Create(Course.Create("CS201", "Data Structures", []), "2027-Spring", capacity: 2);
        Assert.Equal(0, offering.Version);

        offering.MarkChanged();
        Assert.Equal(1, offering.Version);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1001)]
    public void Offering_rejects_capacity_outside_1_to_1000(int capacity) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Offering.Create(Course.Create("CS201", "Data Structures", []), "2027-Spring", capacity));

    [Fact]
    public void Learner_replaces_completed_courses_with_normalised_codes()
    {
        var learner = Learner.Create("  Ava@Example.TEST ", "Ava", ["cs101"]);
        Assert.Equal("ava@example.test", learner.Email);
        Assert.Equal(["CS101"], learner.CompletedCourseCodes);

        learner.ReplaceCompletedCourses(["MA101", "cs101"]);
        Assert.Equal(["CS101", "MA101"], learner.CompletedCourseCodes);

        learner.ReplaceCompletedCourses([]);
        Assert.Empty(learner.CompletedCourseCodes);
    }

    private static Registration Dropped()
    {
        var registration = Registration.Enroll(1, 1, Created);
        registration.Drop(Created);
        return registration;
    }

    private static Registration LeftWaitlist()
    {
        var registration = Registration.Waitlist(1, 1, 1, Created);
        registration.LeaveWaitlist(Created);
        return registration;
    }

    private static Registration RemovedIneligible()
    {
        var registration = Registration.Waitlist(1, 1, 1, Created);
        registration.RemoveIneligible(["CS101"], Created);
        return registration;
    }
}
