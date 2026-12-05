using System.Diagnostics.CodeAnalysis;

namespace CourseRegistration.Core.Results;

/// <summary>
/// The outcome of an operation that can fail for an expected reason: either a value or an <see cref="Error"/>.
/// </summary>
/// <typeparam name="T">The type of the success value.</typeparam>
/// <remarks>
/// Expected failures (validation, not found, business rules) are returned as values so callers must
/// handle them, and the API maps them to ProblemDetails in one place. Exceptions are reserved for
/// programming errors and infrastructure faults.
/// </remarks>
public sealed class Result<T>
{
    private readonly T? _value;

    private Result(T value)
    {
        _value = value;
        Error = null;
    }

    private Result(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        _value = default;
        Error = error;
    }

    /// <summary><see langword="true"/> when the operation succeeded.</summary>
    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess => Error is null;

    /// <summary>The failure, or <see langword="null"/> on success.</summary>
    public Error? Error { get; }

    /// <summary>The success value.</summary>
    /// <exception cref="InvalidOperationException">The result is a failure.</exception>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException($"A failed result has no value (error {Error.Code}).");

    /// <summary>Creates a successful result.</summary>
    public static Result<T> Success(T value) => new(value);

    /// <summary>Creates a failed result.</summary>
    public static Result<T> Failure(Error error) => new(error);

    /// <summary>Allows <c>return value;</c> in methods that return a result.</summary>
    [SuppressMessage("Usage", "CA2225:Operator overloads have named alternates", Justification = "Success() is the named alternate.")]
    public static implicit operator Result<T>(T value) => Success(value);

    /// <summary>Allows <c>return error;</c> in methods that return a result.</summary>
    [SuppressMessage("Usage", "CA2225:Operator overloads have named alternates", Justification = "Failure() is the named alternate.")]
    public static implicit operator Result<T>(Error error) => Failure(error);
}
