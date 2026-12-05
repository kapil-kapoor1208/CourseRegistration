using CourseRegistration.Core.Enums;

namespace CourseRegistration.Core.Exceptions;

/// <summary>
/// Thrown when code asks a <see cref="Entities.Registration"/> for a lifecycle transition that
/// DESIGN.md §4.1 does not allow, for example dropping a registration that is already dropped.
/// </summary>
/// <remarks>
/// The Service layer checks the status before calling a transition, so this exception signals a
/// programming error rather than a caller mistake. It is never mapped to a 4xx response.
/// </remarks>
public sealed class InvalidRegistrationTransitionException : InvalidOperationException
{
    /// <summary>Creates the exception for a rejected transition.</summary>
    /// <param name="transition">The transition that was attempted, for example <c>Drop</c>.</param>
    /// <param name="currentStatus">The status the registration was in.</param>
    public InvalidRegistrationTransitionException(string transition, RegistrationStatus currentStatus)
        : base($"Cannot {transition} a registration whose status is {currentStatus}.")
    {
        Transition = transition;
        CurrentStatus = currentStatus;
    }

    /// <summary>Creates the exception with a default message.</summary>
    public InvalidRegistrationTransitionException()
        : base("The registration transition is not allowed.")
    {
        Transition = string.Empty;
    }

    /// <summary>Creates the exception with a message.</summary>
    public InvalidRegistrationTransitionException(string message)
        : base(message)
    {
        Transition = string.Empty;
    }

    /// <summary>Creates the exception with a message and a cause.</summary>
    public InvalidRegistrationTransitionException(string message, Exception innerException)
        : base(message, innerException)
    {
        Transition = string.Empty;
    }

    /// <summary>The transition that was attempted.</summary>
    public string Transition { get; }

    /// <summary>The status the registration was in when the transition was attempted.</summary>
    public RegistrationStatus CurrentStatus { get; }
}
