namespace CourseRegistration.Core.Abstractions;

/// <summary>
/// Commits the changes made through the repositories as one atomic unit (D-020).
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Saves every pending change in a single commit: either all of them are stored or none are.
    /// </summary>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <exception cref="Exceptions.ConcurrencyConflictException">
    /// Another writer changed an offering this unit of work modified (its <c>Version</c> no longer matches).
    /// </exception>
    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Discards every pending change and forgets every loaded entity, so a retried operation reloads
    /// fresh data instead of reusing stale, modified instances.
    /// </summary>
    void DiscardChanges();
}
