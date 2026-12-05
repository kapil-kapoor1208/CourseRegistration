using CourseRegistration.Core.Entities;
using CourseRegistration.Core.Enums;
using CourseRegistration.Service.Catalog;

namespace CourseRegistration.Service.Registrations;

/// <summary>A registration as returned to callers. Learners are identified by id only, never by email (D-023).</summary>
/// <param name="Id">Registration id.</param>
/// <param name="OfferingId">The offering.</param>
/// <param name="LearnerId">The learner.</param>
/// <param name="Status">Current status.</param>
/// <param name="WaitlistPosition">1-based FIFO position while <c>Waitlisted</c>; otherwise <see langword="null"/>.</param>
/// <param name="CreatedAt">When the registration was created.</param>
/// <param name="StatusChangedAt">When the status last changed.</param>
/// <param name="StatusReason">Why the status last changed, if recorded.</param>
public sealed record RegistrationView(
    int Id,
    int OfferingId,
    int LearnerId,
    RegistrationStatus Status,
    int? WaitlistPosition,
    DateTimeOffset CreatedAt,
    DateTimeOffset StatusChangedAt,
    string? StatusReason)
{
    /// <summary>Builds the view of a registration.</summary>
    /// <param name="registration">The registration.</param>
    /// <param name="waitlistPosition">Its position, when it is waitlisted.</param>
    internal static RegistrationView From(Registration registration, int? waitlistPosition) =>
        new(
            registration.Id,
            registration.OfferingId,
            registration.LearnerId,
            registration.Status,
            registration.Status == RegistrationStatus.Waitlisted ? waitlistPosition : null,
            registration.CreatedAt,
            registration.StatusChangedAt,
            registration.StatusReason);
}

/// <summary>The learner promoted into a freed seat.</summary>
/// <param name="LearnerId">The promoted learner.</param>
/// <param name="RegistrationId">Their registration, now <c>Enrolled</c>.</param>
public sealed record PromotedLearner(int LearnerId, int RegistrationId);

/// <summary>A waitlisted learner skipped and removed during promotion because prerequisites were missing.</summary>
/// <param name="LearnerId">The removed learner.</param>
/// <param name="RegistrationId">Their registration, now <c>RemovedIneligible</c>.</param>
/// <param name="Reason">Always <c>PREREQUISITES_NOT_MET</c>.</param>
/// <param name="MissingPrerequisites">The prerequisite codes the learner was missing.</param>
public sealed record SkippedLearner(int LearnerId, int RegistrationId, string Reason, IReadOnlyList<string> MissingPrerequisites);

/// <summary>
/// The outcome of a drop, listing every side effect (DESIGN.md §5): the status change, the learner
/// promoted (if any), each learner skipped, and the resulting seat counts.
/// </summary>
/// <param name="OfferingId">The offering.</param>
/// <param name="LearnerId">The learner who dropped.</param>
/// <param name="PreviousStatus"><c>Enrolled</c> or <c>Waitlisted</c>.</param>
/// <param name="NewStatus"><c>Dropped</c> or <c>LeftWaitlist</c>.</param>
/// <param name="Promoted">The learner promoted into the freed seat, or <see langword="null"/>.</param>
/// <param name="Skipped">Learners removed as ineligible, in queue order.</param>
/// <param name="Seats">Seat counts after the drop.</param>
public sealed record DropResult(
    int OfferingId,
    int LearnerId,
    RegistrationStatus PreviousStatus,
    RegistrationStatus NewStatus,
    PromotedLearner? Promoted,
    IReadOnlyList<SkippedLearner> Skipped,
    SeatCounts Seats);

/// <summary>One entry of an offering's waitlist.</summary>
/// <param name="Position">1-based FIFO position; position 1 is promoted next if eligible.</param>
/// <param name="LearnerId">The waiting learner.</param>
/// <param name="RegistrationId">Their registration.</param>
/// <param name="QueuedAt">When they joined the waitlist.</param>
public sealed record WaitlistEntryView(int Position, int LearnerId, int RegistrationId, DateTimeOffset QueuedAt);

/// <summary>An offering's waitlist in FIFO order.</summary>
/// <param name="OfferingId">The offering.</param>
/// <param name="Entries">The entries, positions 1..n with no gaps.</param>
public sealed record WaitlistView(int OfferingId, IReadOnlyList<WaitlistEntryView> Entries);
