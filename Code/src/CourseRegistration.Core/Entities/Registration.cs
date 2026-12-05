using CourseRegistration.Core.Enums;
using CourseRegistration.Core.Exceptions;

namespace CourseRegistration.Core.Entities;

/// <summary>
/// A learner's registration in an offering. One table holds enrollments, waitlist entries and their
/// history (D-017); the status follows the lifecycle in DESIGN.md §4.1.
/// </summary>
/// <remarks>
/// <para>
/// Every state change goes through a transition method that rejects transitions the lifecycle does
/// not allow, by throwing <see cref="InvalidRegistrationTransitionException"/>. Rows are never deleted.
/// </para>
/// <para>
/// Timestamps are passed in by the caller rather than read from a clock, so the entity stays pure and
/// deterministic in tests.
/// </para>
/// </remarks>
public class Registration
{
    /// <summary>The <see cref="StatusReason"/> recorded when a waitlisted learner is promoted.</summary>
    public const string PromotedFromWaitlistReason = "PromotedFromWaitlist";

    /// <summary>The prefix of the <see cref="StatusReason"/> recorded when a learner is removed as ineligible.</summary>
    public const string PrerequisitesNotMetReasonPrefix = "PREREQUISITES_NOT_MET: ";

    /// <summary>Maximum length of <see cref="StatusReason"/>.</summary>
    public const int StatusReasonMaxLength = 500;

    /// <summary>Constructor for EF Core materialisation.</summary>
    protected Registration()
    {
    }

    private Registration(int offeringId, int learnerId, RegistrationStatus status, long? queueNumber, DateTimeOffset now)
    {
        OfferingId = offeringId;
        LearnerId = learnerId;
        Status = status;
        QueueNumber = queueNumber;
        CreatedAt = now;
        StatusChangedAt = now;
    }

    /// <summary>Database identity.</summary>
    public int Id { get; private set; }

    /// <summary>The offering registered for.</summary>
    public int OfferingId { get; private set; }

    /// <summary>The learner who registered.</summary>
    public int LearnerId { get; private set; }

    /// <summary>The learner (loaded with completed courses when the waitlist is planned).</summary>
    public Learner? Learner { get; private set; }

    /// <summary>Current lifecycle status.</summary>
    public RegistrationStatus Status { get; private set; }

    /// <summary>
    /// FIFO ticket issued by <see cref="Offering.IssueQueueNumber"/> when the learner joined the waitlist;
    /// <see langword="null"/> for a learner enrolled directly. Kept after promotion as history.
    /// </summary>
    public long? QueueNumber { get; private set; }

    /// <summary>When the registration was created.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When <see cref="Status"/> last changed.</summary>
    public DateTimeOffset StatusChangedAt { get; private set; }

    /// <summary>Why the status last changed, for example <see cref="PromotedFromWaitlistReason"/>.</summary>
    public string? StatusReason { get; private set; }

    /// <summary><see langword="true"/> while the registration is <c>Enrolled</c> or <c>Waitlisted</c>.</summary>
    public bool IsActive => Status.IsActive();

    /// <summary>Creates an <c>Enrolled</c> registration: a seat was free and the learner is eligible.</summary>
    public static Registration Enroll(int offeringId, int learnerId, DateTimeOffset now) =>
        new(offeringId, learnerId, RegistrationStatus.Enrolled, queueNumber: null, now);

    /// <summary>Creates a <c>Waitlisted</c> registration: the offering is full and the learner is eligible.</summary>
    /// <param name="offeringId">The offering.</param>
    /// <param name="learnerId">The learner.</param>
    /// <param name="queueNumber">The FIFO ticket from <see cref="Offering.IssueQueueNumber"/>.</param>
    /// <param name="now">The current time.</param>
    public static Registration Waitlist(int offeringId, int learnerId, long queueNumber, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(queueNumber, 1);
        return new(offeringId, learnerId, RegistrationStatus.Waitlisted, queueNumber, now);
    }

    /// <summary><c>Waitlisted</c> → <c>Enrolled</c>: the learner reached the head of the queue and is eligible.</summary>
    /// <exception cref="InvalidRegistrationTransitionException">The registration is not waitlisted.</exception>
    public void Promote(DateTimeOffset now) =>
        Transition(nameof(Promote), RegistrationStatus.Waitlisted, RegistrationStatus.Enrolled, PromotedFromWaitlistReason, now);

    /// <summary><c>Enrolled</c> → <c>Dropped</c>: the learner gave up their seat, which opens it for promotion.</summary>
    /// <exception cref="InvalidRegistrationTransitionException">The registration is not enrolled.</exception>
    public void Drop(DateTimeOffset now) =>
        Transition(nameof(Drop), RegistrationStatus.Enrolled, RegistrationStatus.Dropped, reason: null, now);

    /// <summary><c>Waitlisted</c> → <c>LeftWaitlist</c>: the learner left the queue. No seat opens (D-008).</summary>
    /// <exception cref="InvalidRegistrationTransitionException">The registration is not waitlisted.</exception>
    public void LeaveWaitlist(DateTimeOffset now) =>
        Transition(nameof(LeaveWaitlist), RegistrationStatus.Waitlisted, RegistrationStatus.LeftWaitlist, reason: null, now);

    /// <summary>
    /// <c>Waitlisted</c> → <c>RemovedIneligible</c>: the learner reached the head of the queue without the
    /// prerequisites and is skipped and removed (D-009). The missing codes are recorded as the reason.
    /// </summary>
    /// <param name="missingPrerequisites">The codes the learner is missing; at least one.</param>
    /// <param name="now">The current time.</param>
    /// <exception cref="InvalidRegistrationTransitionException">The registration is not waitlisted.</exception>
    public void RemoveIneligible(IReadOnlyCollection<string> missingPrerequisites, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(missingPrerequisites);
        if (missingPrerequisites.Count == 0)
        {
            throw new ArgumentException("At least one missing prerequisite is required.", nameof(missingPrerequisites));
        }

        var reason = PrerequisitesNotMetReasonPrefix + string.Join(", ", missingPrerequisites);
        if (reason.Length > StatusReasonMaxLength)
        {
            reason = reason[..StatusReasonMaxLength];
        }

        Transition(nameof(RemoveIneligible), RegistrationStatus.Waitlisted, RegistrationStatus.RemovedIneligible, reason, now);
    }

    private void Transition(string name, RegistrationStatus from, RegistrationStatus to, string? reason, DateTimeOffset now)
    {
        if (Status != from)
        {
            throw new InvalidRegistrationTransitionException(name, Status);
        }

        Status = to;
        StatusReason = reason;
        StatusChangedAt = now;
    }
}
