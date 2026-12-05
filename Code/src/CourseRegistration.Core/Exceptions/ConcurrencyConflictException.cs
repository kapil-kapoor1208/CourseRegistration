namespace CourseRegistration.Core.Exceptions;

/// <summary>
/// Thrown by <see cref="Abstractions.IUnitOfWork.SaveChangesAsync"/> when another writer changed the
/// same offering first (its <c>Version</c> concurrency token no longer matches).
/// </summary>
/// <remarks>
/// Infrastructure translates the persistence-specific exception into this one, so the Service layer
/// can retry without depending on EF Core (DESIGN.md §9, D-019).
/// </remarks>
public sealed class ConcurrencyConflictException : Exception
{
    /// <summary>Creates the exception with a default message.</summary>
    public ConcurrencyConflictException()
        : base("The data was changed by another request.")
    {
    }

    /// <summary>Creates the exception with a message.</summary>
    public ConcurrencyConflictException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and the persistence-specific cause.</summary>
    public ConcurrencyConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
