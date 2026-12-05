using System.ComponentModel.DataAnnotations;
using CourseRegistration.Core.Enums;

namespace CourseRegistration.Api.Contracts;

/// <summary>Request body of <c>POST /api/offerings/{offeringId}/registrations</c>.</summary>
public sealed class EnrollRequest
{
    /// <summary>
    /// The learner to enroll. A <c>Learner</c> caller may pass only their own id (see <c>GET /api/learners/me</c>).
    /// </summary>
    /// <example>101</example>
    [Required]
    [Range(1, int.MaxValue, ErrorMessage = "learnerId must be a positive integer.")]
    public int? LearnerId { get; init; }
}

/// <summary>A registration. Learners are identified by id only (no email).</summary>
/// <param name="Id">Registration id.</param>
/// <param name="OfferingId">The offering.</param>
/// <param name="LearnerId">The learner.</param>
/// <param name="Status">Current status.</param>
/// <param name="WaitlistPosition">1-based position, computed from FIFO order. Set only when <c>Waitlisted</c>.</param>
/// <param name="CreatedAt">When the registration was created.</param>
/// <param name="StatusChangedAt">When the status last changed.</param>
/// <param name="StatusReason">For example <c>PromotedFromWaitlist</c>, or the missing prerequisites for <c>RemovedIneligible</c>.</param>
public sealed record RegistrationResponse(
    int Id,
    int OfferingId,
    int LearnerId,
    RegistrationStatus Status,
    int? WaitlistPosition,
    DateTimeOffset CreatedAt,
    DateTimeOffset StatusChangedAt,
    string? StatusReason);

/// <summary>The learner promoted into a freed seat.</summary>
/// <param name="LearnerId">The promoted learner.</param>
/// <param name="RegistrationId">Their registration, now <c>Enrolled</c>.</param>
public sealed record PromotedLearnerResponse(int LearnerId, int RegistrationId);

/// <summary>A waitlisted learner removed during promotion because prerequisites were missing.</summary>
/// <param name="LearnerId">The removed learner.</param>
/// <param name="RegistrationId">Their registration, now <c>RemovedIneligible</c>.</param>
/// <param name="Reason">Always <c>PREREQUISITES_NOT_MET</c>.</param>
/// <param name="MissingPrerequisites">The missing prerequisite codes.</param>
public sealed record SkippedLearnerResponse(int LearnerId, int RegistrationId, string Reason, IReadOnlyList<string> MissingPrerequisites);

/// <summary>The result of a drop, listing every side effect.</summary>
/// <param name="OfferingId">The offering.</param>
/// <param name="LearnerId">The learner who dropped.</param>
/// <param name="PreviousStatus"><c>Enrolled</c> or <c>Waitlisted</c>.</param>
/// <param name="NewStatus"><c>Dropped</c> or <c>LeftWaitlist</c>.</param>
/// <param name="Promoted">The learner promoted into the freed seat, or null if none was eligible or nobody was waiting.</param>
/// <param name="Skipped">Waitlisted learners removed as ineligible during this promotion, in queue order.</param>
/// <param name="Seats">Seat counts after the drop.</param>
public sealed record DropResultResponse(
    int OfferingId,
    int LearnerId,
    RegistrationStatus PreviousStatus,
    RegistrationStatus NewStatus,
    PromotedLearnerResponse? Promoted,
    IReadOnlyList<SkippedLearnerResponse> Skipped,
    SeatCountsResponse Seats);

/// <summary>One waitlist entry.</summary>
/// <param name="Position">1-based position; position 1 is promoted next if eligible.</param>
/// <param name="LearnerId">The waiting learner.</param>
/// <param name="RegistrationId">Their registration.</param>
/// <param name="QueuedAt">When they joined the waitlist.</param>
public sealed record WaitlistEntryResponse(int Position, int LearnerId, int RegistrationId, DateTimeOffset QueuedAt);

/// <summary>An offering's waitlist in FIFO order.</summary>
/// <param name="OfferingId">The offering.</param>
/// <param name="Entries">Entries ordered by position.</param>
public sealed record WaitlistResponse(int OfferingId, IReadOnlyList<WaitlistEntryResponse> Entries);
