using CourseRegistration.Core.Entities;

namespace CourseRegistration.Core.Abstractions;

/// <summary>Data access for <see cref="Learner"/>. Emails passed in are already normalised (trimmed, lower-case).</summary>
public interface ILearnerRepository
{
    /// <summary>Returns the learner with completed courses, tracked for update, or <see langword="null"/>.</summary>
    Task<Learner?> GetByIdAsync(int learnerId, CancellationToken cancellationToken = default);

    /// <summary>Returns the learner with completed courses, or <see langword="null"/>.</summary>
    Task<Learner?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);

    /// <summary>Returns only the id of the learner with this email, or <see langword="null"/>.</summary>
    Task<int?> GetIdByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);

    /// <summary>Returns <see langword="true"/> when the learner exists.</summary>
    Task<bool> ExistsAsync(int learnerId, CancellationToken cancellationToken = default);

    /// <summary>Returns <see langword="true"/> when a learner has this email.</summary>
    Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken = default);

    /// <summary>Adds a new learner; it is stored by the next <see cref="IUnitOfWork.SaveChangesAsync"/>.</summary>
    void Add(Learner learner);
}
