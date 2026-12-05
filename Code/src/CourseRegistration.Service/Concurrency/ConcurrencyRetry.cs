using CourseRegistration.Core.Abstractions;
using CourseRegistration.Core.Exceptions;
using CourseRegistration.Core.Results;
using Microsoft.Extensions.Logging;

namespace CourseRegistration.Service.Concurrency;

/// <summary>
/// Re-runs a whole operation when its save loses an optimistic-concurrency race (DESIGN.md §9 step 2).
/// </summary>
/// <remarks>
/// The operation is attempted once and then retried up to <see cref="MaxRetries"/> times. Before each
/// retry the unit of work discards its pending changes, so the next attempt reloads fresh data. When
/// every attempt conflicts, the result is <see cref="ErrorCode.ConcurrencyConflict"/> (HTTP 409).
/// </remarks>
public sealed class ConcurrencyRetry(ILogger<ConcurrencyRetry> logger)
{
    /// <summary>The number of retries after the first attempt.</summary>
    public const int MaxRetries = 3;

    /// <summary>Runs <paramref name="operation"/>, retrying it on <see cref="ConcurrencyConflictException"/>.</summary>
    /// <typeparam name="T">The result value type.</typeparam>
    /// <param name="unitOfWork">The unit of work the operation saves through; reset between attempts.</param>
    /// <param name="operationName">A short name for logs, for example <c>Enroll</c>.</param>
    /// <param name="operation">The whole operation: lock, load, decide, save.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    public async Task<Result<T>> ExecuteAsync<T>(
        IUnitOfWork unitOfWork,
        string operationName,
        Func<CancellationToken, Task<Result<T>>> operation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(operation);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await operation(cancellationToken).ConfigureAwait(false);
            }
            catch (ConcurrencyConflictException) when (attempt <= MaxRetries)
            {
                logger.LogWarning("{Operation} lost a concurrency race on attempt {Attempt}; retrying.", operationName, attempt);
                unitOfWork.DiscardChanges();
            }
            catch (ConcurrencyConflictException)
            {
                logger.LogWarning("{Operation} gave up after {Attempts} concurrency conflicts.", operationName, attempt);
                unitOfWork.DiscardChanges();
                return new Error(ErrorCode.ConcurrencyConflict, "The offering was changed by other requests at the same time. Please retry.");
            }
        }
    }
}
