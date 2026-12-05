using CourseRegistration.Core.Results;

namespace CourseRegistration.Service.Learners;

/// <summary>
/// The learner registry: learners identified by a unique email, and their completed courses (D-011, D-014).
/// </summary>
public interface ILearnerService
{
    /// <summary>
    /// Creates a learner. Fails with <see cref="ErrorCode.ValidationFailed"/> or
    /// <see cref="ErrorCode.LearnerEmailExists"/> (the comparison ignores case and surrounding whitespace).
    /// </summary>
    Task<Result<LearnerView>> CreateAsync(CreateLearnerCommand command, CancellationToken cancellationToken = default);

    /// <summary>Gets a learner by id. Fails with <see cref="ErrorCode.LearnerNotFound"/>.</summary>
    Task<Result<LearnerView>> GetByIdAsync(int learnerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the learner with this email (exact, case-insensitive) as a list of zero or one item.
    /// Fails with <see cref="ErrorCode.ValidationFailed"/> when the email is malformed.
    /// </summary>
    Task<Result<IReadOnlyList<LearnerView>>> FindByEmailAsync(string? email, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the learner with this email, or fails with <see cref="ErrorCode.LearnerNotFound"/>.
    /// Used for <c>GET /api/learners/me</c>, where the email comes from the caller's token.
    /// </summary>
    Task<Result<LearnerView>> GetByEmailAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolves the id of the learner with this email (case-insensitive), or <see langword="null"/> when
    /// there is no such learner. Used to link an authenticated caller to their learner record.
    /// </summary>
    Task<int?> FindIdByEmailAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the learner's completed courses. Existing registrations are not changed (A2).
    /// Fails with <see cref="ErrorCode.ValidationFailed"/> or <see cref="ErrorCode.LearnerNotFound"/>.
    /// </summary>
    Task<Result<LearnerView>> ReplaceCompletedCoursesAsync(int learnerId, IReadOnlyCollection<string>? completedCourseCodes, CancellationToken cancellationToken = default);
}
