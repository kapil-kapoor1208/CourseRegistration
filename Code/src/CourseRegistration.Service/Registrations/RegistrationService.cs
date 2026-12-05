using CourseRegistration.Core.Abstractions;
using CourseRegistration.Core.DomainServices;
using CourseRegistration.Core.Entities;
using CourseRegistration.Core.Enums;
using CourseRegistration.Core.Results;
using CourseRegistration.Service.Catalog;
using CourseRegistration.Service.Concurrency;
using Microsoft.Extensions.Logging;

namespace CourseRegistration.Service.Registrations;

/// <summary>
/// Default <see cref="IRegistrationService"/>. It only <b>orchestrates</b> (D-033); the business decisions
/// are made by Core: <see cref="PrerequisitePolicy"/>, <see cref="WaitlistPromotion"/> and the
/// <see cref="Registration"/> and <see cref="Offering"/> methods.
/// </summary>
/// <remarks>
/// Every write follows the same steps (DESIGN.md §6):
/// <list type="number">
/// <item>take the offering's lock (<see cref="OfferingLockProvider"/>);</item>
/// <item>load the data through the repositories;</item>
/// <item>ask Core to decide, and apply the decision through entity methods;</item>
/// <item>bump <see cref="Offering.Version"/> and commit with exactly one <see cref="IUnitOfWork.SaveChangesAsync"/>;</item>
/// <item>on a concurrency conflict, discard everything and retry the whole operation (<see cref="ConcurrencyRetry"/>).</item>
/// </list>
/// All checks run before any change, so a rejected request writes nothing (invariant I7).
/// </remarks>
public sealed class RegistrationService(
    IOfferingRepository offerings,
    ILearnerRepository learners,
    IRegistrationRepository registrations,
    IUnitOfWork unitOfWork,
    OfferingLockProvider offeringLocks,
    ConcurrencyRetry retry,
    TimeProvider timeProvider,
    ILogger<RegistrationService> logger) : IRegistrationService
{
    /// <summary>The <see cref="SkippedLearner.Reason"/> for a learner removed as ineligible.</summary>
    public const string PrerequisitesNotMetReason = "PREREQUISITES_NOT_MET";

    /// <inheritdoc />
    public Task<Result<RegistrationView>> EnrollAsync(int offeringId, int learnerId, CancellationToken cancellationToken = default)
    {
        if (ValidateIds(offeringId, learnerId) is { } invalid)
        {
            return Task.FromResult(Result<RegistrationView>.Failure(invalid));
        }

        return retry.ExecuteAsync(unitOfWork, "Enroll", ct => EnrollOnceAsync(offeringId, learnerId, ct), cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<DropResult>> DropAsync(int offeringId, int learnerId, CancellationToken cancellationToken = default)
    {
        if (ValidateIds(offeringId, learnerId) is { } invalid)
        {
            return Task.FromResult(Result<DropResult>.Failure(invalid));
        }

        return retry.ExecuteAsync(unitOfWork, "Drop", ct => DropOnceAsync(offeringId, learnerId, ct), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<RegistrationView>> GetActiveAsync(int offeringId, int learnerId, CancellationToken cancellationToken = default)
    {
        if (await CheckExistsAsync(offeringId, learnerId, cancellationToken).ConfigureAwait(false) is { } missing)
        {
            return missing;
        }

        var active = await registrations.GetActiveAsync(offeringId, learnerId, cancellationToken).ConfigureAwait(false);
        if (active is null)
        {
            return NotRegistered(offeringId, learnerId);
        }

        return await ToViewAsync(active, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<RegistrationView>>> ListAsync(int offeringId, RegistrationStatus? status, CancellationToken cancellationToken = default)
    {
        if (!await offerings.ExistsAsync(offeringId, cancellationToken).ConfigureAwait(false))
        {
            return OfferingNotFound(offeringId);
        }

        var rows = await registrations.ListAsync(offeringId, status, cancellationToken).ConfigureAwait(false);

        // Waitlisted rows arrive in queue order, so their rank is their position.
        var position = 0;
        IReadOnlyList<RegistrationView> views = rows
            .Select(r => RegistrationView.From(r, r.Status == RegistrationStatus.Waitlisted ? ++position : null))
            .ToList();
        return Result<IReadOnlyList<RegistrationView>>.Success(views);
    }

    /// <inheritdoc />
    public async Task<Result<WaitlistView>> GetWaitlistAsync(int offeringId, CancellationToken cancellationToken = default)
    {
        if (!await offerings.ExistsAsync(offeringId, cancellationToken).ConfigureAwait(false))
        {
            return OfferingNotFound(offeringId);
        }

        var waiting = await registrations.ListAsync(offeringId, RegistrationStatus.Waitlisted, cancellationToken).ConfigureAwait(false);
        var entries = waiting
            .Select((r, index) => new WaitlistEntryView(index + 1, r.LearnerId, r.Id, r.CreatedAt))
            .ToList();
        return new WaitlistView(offeringId, entries);
    }

    /// <summary>One attempt at an enroll (DESIGN.md §6.1). Runs entirely inside the offering's lock.</summary>
    private async Task<Result<RegistrationView>> EnrollOnceAsync(int offeringId, int learnerId, CancellationToken cancellationToken)
    {
        using var _ = await offeringLocks.AcquireAsync(offeringId, cancellationToken).ConfigureAwait(false);

        var offering = await offerings.GetByIdAsync(offeringId, cancellationToken).ConfigureAwait(false);
        if (offering is null)
        {
            return OfferingNotFound(offeringId);
        }

        var learner = await learners.GetByIdAsync(learnerId, cancellationToken).ConfigureAwait(false);
        if (learner is null)
        {
            return LearnerNotFound(learnerId);
        }

        // "Enroll only once" (A5): an active registration is reported, not duplicated.
        var active = await registrations.GetActiveAsync(offeringId, learnerId, cancellationToken).ConfigureAwait(false);
        if (active is not null)
        {
            var current = await ToViewAsync(active, cancellationToken).ConfigureAwait(false);
            return active.Status == RegistrationStatus.Enrolled
                ? new Error(ErrorCode.AlreadyEnrolled, $"Learner {learnerId} is already enrolled in offering {offeringId}.") { CurrentState = current }
                : new Error(ErrorCode.AlreadyWaitlisted, $"Learner {learnerId} is already waitlisted for offering {offeringId} at position {current.WaitlistPosition}.") { CurrentState = current };
        }

        // Core decides eligibility (A1, A3): ineligible learners are rejected, never waitlisted.
        var course = offering.Course ?? throw new InvalidOperationException("The offering's course was not loaded.");
        var missing = PrerequisitePolicy.Missing(course.PrerequisiteCodes, learner.CompletedCourseCodes);
        if (missing.Count > 0)
        {
            return new Error(ErrorCode.PrerequisitesNotMet, $"Learner {learnerId} has not completed all prerequisites for {course.Code}.")
            {
                MissingPrerequisites = missing,
            };
        }

        // Core decides seat or waitlist (I1, I4); the queue number fixes FIFO order (I5).
        var counts = await registrations.GetCountsAsync(offeringId, cancellationToken).ConfigureAwait(false);
        var now = timeProvider.GetUtcNow();
        var registration = offering.HasFreeSeat(counts.EnrolledCount)
            ? Registration.Enroll(offeringId, learnerId, now)
            : Registration.Waitlist(offeringId, learnerId, offering.IssueQueueNumber(), now);

        registrations.Add(registration);
        offering.MarkChanged();
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        logger.LogInformation(
            "Learner {LearnerId} registered for offering {OfferingId} as {Status}.", learnerId, offeringId, registration.Status);
        return await ToViewAsync(registration, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>One attempt at a drop with promotion (DESIGN.md §6.2). Runs entirely inside the offering's lock.</summary>
    private async Task<Result<DropResult>> DropOnceAsync(int offeringId, int learnerId, CancellationToken cancellationToken)
    {
        using var _ = await offeringLocks.AcquireAsync(offeringId, cancellationToken).ConfigureAwait(false);

        var offering = await offerings.GetByIdAsync(offeringId, cancellationToken).ConfigureAwait(false);
        if (offering is null)
        {
            return OfferingNotFound(offeringId);
        }

        if (!await learners.ExistsAsync(learnerId, cancellationToken).ConfigureAwait(false))
        {
            return LearnerNotFound(learnerId);
        }

        // A repeated drop finds no active registration and changes nothing (A8).
        var active = await registrations.GetActiveAsync(offeringId, learnerId, cancellationToken).ConfigureAwait(false);
        if (active is null)
        {
            return NotRegistered(offeringId, learnerId);
        }

        var previousStatus = active.Status;
        var now = timeProvider.GetUtcNow();
        var plan = PromotionPlan.Empty;

        if (previousStatus == RegistrationStatus.Waitlisted)
        {
            // Leaving the waitlist opens no seat, so nobody is promoted (D-008).
            active.LeaveWaitlist(now);
        }
        else
        {
            var countsBefore = await registrations.GetCountsAsync(offeringId, cancellationToken).ConfigureAwait(false);
            active.Drop(now);

            // The dropped seat is free now; Core decides who fills it (skip-and-remove, D-009).
            var freeSeats = offering.SeatsAvailable(countsBefore.EnrolledCount - 1);
            var waitlist = await registrations.GetWaitlistAsync(offeringId, cancellationToken).ConfigureAwait(false);
            var candidates = waitlist
                .Select(r => new WaitlistCandidate(r, r.Learner?.CompletedCourseCodes ?? []))
                .ToList();
            var prerequisites = offering.Course?.PrerequisiteCodes ?? [];

            plan = WaitlistPromotion.Plan(freeSeats, candidates, prerequisites);
            foreach (var skipped in plan.Skipped)
            {
                skipped.Registration.RemoveIneligible(skipped.MissingPrerequisites, now);
            }

            foreach (var promoted in plan.Promoted)
            {
                promoted.Promote(now);
            }
        }

        offering.MarkChanged();
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        LogDrop(offeringId, learnerId, active.Status, plan);
        var countsAfter = await registrations.GetCountsAsync(offeringId, cancellationToken).ConfigureAwait(false);
        return new DropResult(
            offeringId,
            learnerId,
            previousStatus,
            active.Status,
            plan.Promoted.Select(r => new PromotedLearner(r.LearnerId, r.Id)).FirstOrDefault(),
            plan.Skipped.Select(s => new SkippedLearner(s.Registration.LearnerId, s.Registration.Id, PrerequisitesNotMetReason, s.MissingPrerequisites)).ToList(),
            CatalogService.ToSeatCounts(offering, countsAfter));
    }

    private void LogDrop(int offeringId, int learnerId, RegistrationStatus newStatus, PromotionPlan plan)
    {
        logger.LogInformation("Learner {LearnerId} left offering {OfferingId} ({Status}).", learnerId, offeringId, newStatus);
        foreach (var skipped in plan.Skipped)
        {
            logger.LogInformation(
                "Learner {LearnerId} was removed from the waitlist of offering {OfferingId}: prerequisites not met.",
                skipped.Registration.LearnerId,
                offeringId);
        }

        foreach (var promoted in plan.Promoted)
        {
            logger.LogInformation("Learner {LearnerId} was promoted from the waitlist of offering {OfferingId}.", promoted.LearnerId, offeringId);
        }
    }

    private async Task<RegistrationView> ToViewAsync(Registration registration, CancellationToken cancellationToken)
    {
        int? position = registration is { Status: RegistrationStatus.Waitlisted, QueueNumber: { } queueNumber }
            ? await registrations.GetWaitlistPositionAsync(registration.OfferingId, queueNumber, cancellationToken).ConfigureAwait(false)
            : null;
        return RegistrationView.From(registration, position);
    }

    /// <summary>Checks existence in the documented order: offering first, then learner.</summary>
    private async Task<Error?> CheckExistsAsync(int offeringId, int learnerId, CancellationToken cancellationToken)
    {
        if (!await offerings.ExistsAsync(offeringId, cancellationToken).ConfigureAwait(false))
        {
            return OfferingNotFound(offeringId);
        }

        return await learners.ExistsAsync(learnerId, cancellationToken).ConfigureAwait(false)
            ? null
            : LearnerNotFound(learnerId);
    }

    private static Error? ValidateIds(int offeringId, int learnerId)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (offeringId < 1)
        {
            errors["offeringId"] = ["offeringId must be a positive integer."];
        }

        if (learnerId < 1)
        {
            errors["learnerId"] = ["learnerId must be a positive integer."];
        }

        return errors.Count == 0 ? null : Error.Validation(errors);
    }

    private static Error OfferingNotFound(int offeringId) => new(ErrorCode.OfferingNotFound, $"Offering {offeringId} does not exist.");

    private static Error LearnerNotFound(int learnerId) => new(ErrorCode.LearnerNotFound, $"Learner {learnerId} does not exist.");

    private static Error NotRegistered(int offeringId, int learnerId) =>
        new(ErrorCode.NotRegistered, $"Learner {learnerId} has no active registration for offering {offeringId}.");
}
