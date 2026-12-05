using CourseRegistration.Core.Abstractions;
using CourseRegistration.Core.Common;
using CourseRegistration.Core.Entities;
using CourseRegistration.Core.Results;
using CourseRegistration.Service.Common;
using CourseRegistration.Service.Concurrency;

namespace CourseRegistration.Service.Learners;

/// <summary>Default <see cref="ILearnerService"/>.</summary>
public sealed class LearnerService(
    ILearnerRepository learners,
    IUnitOfWork unitOfWork,
    LearnerCreationLock creationLock) : ILearnerService
{
    /// <summary>Maximum number of completed courses per learner.</summary>
    public const int MaxCompletedCourses = 200;

    /// <inheritdoc />
    public async Task<Result<LearnerView>> CreateAsync(CreateLearnerCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var validation = new ValidationErrors();
        if (!EmailAddress.TryNormalize(command.Email, out var email))
        {
            validation.Add("email", $"email must be a valid address of at most {EmailAddress.MaxLength} characters.");
        }

        validation.RequireText("displayName", command.DisplayName, Learner.DisplayNameMaxLength);
        var completed = validation.NormalizeCourseCodes("completedCourseCodes", command.CompletedCourseCodes, MaxCompletedCourses);
        if (validation.HasErrors)
        {
            return validation.ToError();
        }

        // The uniqueness check and the insert must not interleave (invariant I8). On SQL Server the
        // unique index is the backstop across instances.
        using var _ = await creationLock.AcquireAsync(cancellationToken).ConfigureAwait(false);

        if (await learners.EmailExistsAsync(email, cancellationToken).ConfigureAwait(false))
        {
            return new Error(ErrorCode.LearnerEmailExists, "A learner with this email already exists.");
        }

        var learner = Learner.Create(email, command.DisplayName!, completed);
        learners.Add(learner);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ToView(learner);
    }

    /// <inheritdoc />
    public async Task<Result<LearnerView>> GetByIdAsync(int learnerId, CancellationToken cancellationToken = default)
    {
        var learner = await learners.GetByIdAsync(learnerId, cancellationToken).ConfigureAwait(false);
        return learner is null ? NotFound(learnerId) : ToView(learner);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<LearnerView>>> FindByEmailAsync(string? email, CancellationToken cancellationToken = default)
    {
        if (!EmailAddress.TryNormalize(email, out var normalized))
        {
            return Error.Validation("email", $"email must be a valid address of at most {EmailAddress.MaxLength} characters.");
        }

        var learner = await learners.GetByEmailAsync(normalized, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<LearnerView> matches = learner is null ? [] : [ToView(learner)];
        return Result<IReadOnlyList<LearnerView>>.Success(matches);
    }

    /// <inheritdoc />
    public async Task<Result<LearnerView>> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(email);
        var learner = await learners.GetByEmailAsync(EmailAddress.Canonicalize(email), cancellationToken).ConfigureAwait(false);
        return learner is null
            ? new Error(ErrorCode.LearnerNotFound, "No learner record exists for the signed-in user.")
            : ToView(learner);
    }

    /// <inheritdoc />
    public Task<int?> FindIdByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(email);
        return learners.GetIdByEmailAsync(EmailAddress.Canonicalize(email), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<LearnerView>> ReplaceCompletedCoursesAsync(int learnerId, IReadOnlyCollection<string>? completedCourseCodes, CancellationToken cancellationToken = default)
    {
        var validation = new ValidationErrors();
        if (completedCourseCodes is null)
        {
            validation.Add("completedCourseCodes", "completedCourseCodes is required.");
        }

        var completed = validation.NormalizeCourseCodes("completedCourseCodes", completedCourseCodes, MaxCompletedCourses);
        if (validation.HasErrors)
        {
            return validation.ToError();
        }

        var learner = await learners.GetByIdAsync(learnerId, cancellationToken).ConfigureAwait(false);
        if (learner is null)
        {
            return NotFound(learnerId);
        }

        learner.ReplaceCompletedCourses(completed);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ToView(learner);
    }

    private static Error NotFound(int learnerId) => new(ErrorCode.LearnerNotFound, $"Learner {learnerId} does not exist.");

    private static LearnerView ToView(Learner learner) =>
        new(learner.Id, learner.Email, learner.DisplayName, learner.CompletedCourseCodes);
}
