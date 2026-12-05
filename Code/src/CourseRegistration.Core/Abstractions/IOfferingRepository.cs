using CourseRegistration.Core.Entities;

namespace CourseRegistration.Core.Abstractions;

/// <summary>Data access for <see cref="Offering"/>.</summary>
public interface IOfferingRepository
{
    /// <summary>
    /// Returns the offering with its course and prerequisites, tracked for update, or <see langword="null"/>.
    /// </summary>
    Task<Offering?> GetByIdAsync(int offeringId, CancellationToken cancellationToken = default);

    /// <summary>Returns <see langword="true"/> when the offering exists.</summary>
    Task<bool> ExistsAsync(int offeringId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns offerings with their course and prerequisites, ordered by id, optionally only those of
    /// one course (normalised code).
    /// </summary>
    Task<IReadOnlyList<Offering>> ListAsync(string? courseCode, CancellationToken cancellationToken = default);

    /// <summary>Adds a new offering; it is stored by the next <see cref="IUnitOfWork.SaveChangesAsync"/>.</summary>
    void Add(Offering offering);
}
