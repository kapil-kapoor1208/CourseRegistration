using System.Collections.Concurrent;

namespace CourseRegistration.Service.Concurrency;

/// <summary>
/// Hands out one <see cref="AsyncLock"/> per offering id (DESIGN.md §9 step 1, D-019).
/// </summary>
/// <remarks>
/// <para>
/// Enroll and drop hold their offering's lock from the first read to the commit, so requests for the
/// same offering run one at a time while different offerings run in parallel (AS-14). This is the
/// primary guard against overselling and double promotion, and it works on the InMemory provider,
/// which has no transactions.
/// </para>
/// <para>
/// The lock covers one process only. Across instances, the <c>Offering.Version</c> concurrency token
/// and <see cref="ConcurrencyRetry"/> take over. Locks are kept for the life of the process; there is
/// one small object per offering ever touched, which is acceptable at this scale.
/// </para>
/// </remarks>
public sealed class OfferingLockProvider : IDisposable
{
    private readonly ConcurrentDictionary<int, AsyncLock> _locks = new();

    /// <summary>Waits for, then takes, the lock of one offering.</summary>
    /// <param name="offeringId">The offering to lock.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>A handle that releases the lock when disposed.</returns>
    public Task<IDisposable> AcquireAsync(int offeringId, CancellationToken cancellationToken = default) =>
        _locks.GetOrAdd(offeringId, static _ => new AsyncLock()).AcquireAsync(cancellationToken);

    /// <summary>Disposes every lock. Called by the DI container at shutdown.</summary>
    public void Dispose()
    {
        foreach (var offeringLock in _locks.Values)
        {
            offeringLock.Dispose();
        }

        _locks.Clear();
    }
}
