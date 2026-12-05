using CourseRegistration.Core.Abstractions;
using CourseRegistration.Core.Exceptions;
using CourseRegistration.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CourseRegistration.Infrastructure.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IUnitOfWork"/>: exactly one <c>SaveChanges</c> per call (D-020).
/// </summary>
/// <remarks>
/// On SQL Server, EF wraps one <c>SaveChanges</c> in a transaction, so the commit is atomic: a failed save,
/// including a concurrency conflict, stores nothing. The InMemory provider (Development and tests) detects
/// a stale <c>Version</c> too, but it is <b>not</b> transactional: rows inserted earlier in the same save can be
/// kept (verified by SVC-CON-06). In a single process this cannot happen through the services, because the
/// per-offering lock stops two writers from racing; see LIMITATIONS.md.
/// EF's <see cref="DbUpdateConcurrencyException"/> is translated into Core's
/// <see cref="ConcurrencyConflictException"/>, so the Service layer never sees an EF type (D-032).
/// </remarks>
internal sealed class EfUnitOfWork(RegistrationDbContext db) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyConflictException("Another request changed the same offering first.", ex);
        }
    }

    public void DiscardChanges() => db.ChangeTracker.Clear();
}
