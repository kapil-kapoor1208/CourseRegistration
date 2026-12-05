namespace CourseRegistration.Service.Concurrency;

/// <summary>
/// A non-reentrant asynchronous mutual-exclusion lock built on <see cref="SemaphoreSlim"/>.
/// </summary>
/// <remarks>
/// Dispose the handle returned by <see cref="AcquireAsync"/> to release the lock, ideally with <c>using</c>.
/// Dispose the lock itself only when nothing can wait on it any more (the DI container does this at shutdown).
/// </remarks>
public class AsyncLock : IDisposable
{
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private bool _disposed;

    /// <inheritdoc />
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Releases the semaphore.</summary>
    /// <param name="disposing"><see langword="true"/> when called from <see cref="Dispose()"/>.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed && disposing)
        {
            _semaphore.Dispose();
        }

        _disposed = true;
    }

    /// <summary>Waits until the lock is free, then takes it.</summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>A handle that releases the lock when disposed.</returns>
    public async Task<IDisposable> AcquireAsync(CancellationToken cancellationToken = default)
    {
        await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        return new Releaser(_semaphore);
    }

    /// <summary>Releases the semaphore exactly once, even if disposed twice.</summary>
    private sealed class Releaser(SemaphoreSlim semaphore) : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                semaphore.Release();
            }
        }
    }
}

/// <summary>
/// Serialises learner creation in this process, so the unique-email check and the insert cannot
/// interleave (invariant I8). On SQL Server the unique index on <c>Learner.Email</c> is the backstop
/// across instances (DESIGN.md §4, §9).
/// </summary>
public sealed class LearnerCreationLock : AsyncLock;

/// <summary>
/// Serialises catalog writes (course and offering creation) in this process, so the unique-code check
/// and the insert cannot interleave. On SQL Server the unique index on <c>Course.Code</c> is the backstop.
/// </summary>
public sealed class CatalogWriteLock : AsyncLock;
