using CourseRegistration.Core.Entities;
using CourseRegistration.Core.Enums;

namespace CourseRegistration.Core.Abstractions;

/// <summary>Seat and waitlist counts for one offering, derived from its registrations (D-018).</summary>
/// <param name="EnrolledCount">Number of <c>Enrolled</c> registrations.</param>
/// <param name="WaitlistCount">Number of <c>Waitlisted</c> registrations.</param>
public readonly record struct RegistrationCounts(int EnrolledCount, int WaitlistCount);

/// <summary>
/// Data access for <see cref="Registration"/>. The methods are query-specific on purpose: each one
/// answers a question the registration rules ask (D-032).
/// </summary>
public interface IRegistrationRepository
{
    /// <summary>
    /// Returns the learner's <b>active</b> (<c>Enrolled</c> or <c>Waitlisted</c>) registration in the
    /// offering, tracked for update, or <see langword="null"/>. Terminal rows are ignored.
    /// </summary>
    Task<Registration?> GetActiveAsync(int offeringId, int learnerId, CancellationToken cancellationToken = default);

    /// <summary>Returns the number of <c>Enrolled</c> and <c>Waitlisted</c> registrations in the offering.</summary>
    Task<RegistrationCounts> GetCountsAsync(int offeringId, CancellationToken cancellationToken = default);

    /// <summary>Returns the counts for several offerings at once; offerings with no registrations are omitted.</summary>
    Task<IReadOnlyDictionary<int, RegistrationCounts>> GetCountsAsync(IReadOnlyCollection<int> offeringIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the offering's <c>Waitlisted</c> registrations in FIFO order (ascending queue number),
    /// tracked for update, each with its learner's completed courses loaded.
    /// </summary>
    Task<IReadOnlyList<Registration>> GetWaitlistAsync(int offeringId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the 1-based waitlist position of a ticket: the number of <c>Waitlisted</c> registrations
    /// in the offering whose queue number is less than or equal to <paramref name="queueNumber"/>.
    /// </summary>
    Task<int> GetWaitlistPositionAsync(int offeringId, long queueNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the offering's registrations, read-only, optionally filtered by status, ordered by status,
    /// then queue number, then creation time.
    /// </summary>
    Task<IReadOnlyList<Registration>> ListAsync(int offeringId, RegistrationStatus? status, CancellationToken cancellationToken = default);

    /// <summary>Adds a new registration; it is stored by the next <see cref="IUnitOfWork.SaveChangesAsync"/>.</summary>
    void Add(Registration registration);
}
