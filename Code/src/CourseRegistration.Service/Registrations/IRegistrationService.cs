using CourseRegistration.Core.Enums;
using CourseRegistration.Core.Results;

namespace CourseRegistration.Service.Registrations;

/// <summary>
/// Enroll, drop and FIFO waitlist promotion for course offerings (the brief's core slice).
/// </summary>
/// <remarks>
/// The caller must already be authorized for <c>learnerId</c>: the API layer enforces the
/// Self-or-Admin rule before calling these methods (DESIGN.md §8.4, §8.5).
/// </remarks>
public interface IRegistrationService
{
    /// <summary>
    /// Enrolls the learner if a seat is free, or adds them to the end of the waitlist if the offering is full
    /// (AC1, AC2). Fails with <see cref="ErrorCode.OfferingNotFound"/>, <see cref="ErrorCode.LearnerNotFound"/>,
    /// <see cref="ErrorCode.AlreadyEnrolled"/>, <see cref="ErrorCode.AlreadyWaitlisted"/> (both carry the
    /// current registration), <see cref="ErrorCode.PrerequisitesNotMet"/> or <see cref="ErrorCode.ConcurrencyConflict"/>.
    /// A failure never changes any data.
    /// </summary>
    Task<Result<RegistrationView>> EnrollAsync(int offeringId, int learnerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Drops the learner's active registration (AC3). An enrolled learner becomes <c>Dropped</c> and the
    /// earliest eligible waitlisted learner is promoted, skipping and removing ineligible ones (AC4). A
    /// waitlisted learner becomes <c>LeftWaitlist</c> and nobody is promoted. Fails with
    /// <see cref="ErrorCode.OfferingNotFound"/>, <see cref="ErrorCode.LearnerNotFound"/>,
    /// <see cref="ErrorCode.NotRegistered"/> (including a repeated drop) or
    /// <see cref="ErrorCode.ConcurrencyConflict"/>. A failure never changes any data (AC5).
    /// </summary>
    Task<Result<DropResult>> DropAsync(int offeringId, int learnerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the learner's active registration with their waitlist position. Fails with
    /// <see cref="ErrorCode.OfferingNotFound"/>, <see cref="ErrorCode.LearnerNotFound"/> or <see cref="ErrorCode.NotRegistered"/>.
    /// </summary>
    Task<Result<RegistrationView>> GetActiveAsync(int offeringId, int learnerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists the offering's registrations, including history, optionally filtered by status.
    /// Fails with <see cref="ErrorCode.OfferingNotFound"/>.
    /// </summary>
    Task<Result<IReadOnlyList<RegistrationView>>> ListAsync(int offeringId, RegistrationStatus? status, CancellationToken cancellationToken = default);

    /// <summary>Gets the offering's waitlist in FIFO order. Fails with <see cref="ErrorCode.OfferingNotFound"/>.</summary>
    Task<Result<WaitlistView>> GetWaitlistAsync(int offeringId, CancellationToken cancellationToken = default);
}
