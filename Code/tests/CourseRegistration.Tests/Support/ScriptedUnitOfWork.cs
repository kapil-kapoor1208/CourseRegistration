using CourseRegistration.Core.Abstractions;

namespace CourseRegistration.Tests.Support;

/// <summary>
/// Shared, per-test script for <see cref="ScriptedUnitOfWork"/>: counts saves and decides which of them fail.
/// Used only by failure and retry tests (D-034); every other test uses the real unit of work.
/// </summary>
public sealed class SaveScript
{
    private readonly Queue<Exception> _failures = new();
    private int _saveCalls;

    /// <summary>The number of times <c>SaveChangesAsync</c> was called, including failed calls.</summary>
    public int SaveCalls => Volatile.Read(ref _saveCalls);

    /// <summary>Makes the next <paramref name="times"/> saves throw the exception created by <paramref name="create"/>.</summary>
    public SaveScript FailNext(int times, Func<Exception> create)
    {
        for (var i = 0; i < times; i++)
        {
            _failures.Enqueue(create());
        }

        return this;
    }

    internal Exception? NextFailure()
    {
        Interlocked.Increment(ref _saveCalls);
        lock (_failures)
        {
            return _failures.Count > 0 ? _failures.Dequeue() : null;
        }
    }
}

/// <summary>
/// An <see cref="IUnitOfWork"/> decorator that counts saves and injects scripted failures before the
/// real save runs, so nothing is written when a failure is injected.
/// </summary>
public sealed class ScriptedUnitOfWork(IUnitOfWork inner, SaveScript script) : IUnitOfWork
{
    /// <inheritdoc />
    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        script.NextFailure() is { } failure ? Task.FromException(failure) : inner.SaveChangesAsync(cancellationToken);

    /// <inheritdoc />
    public void DiscardChanges() => inner.DiscardChanges();
}
