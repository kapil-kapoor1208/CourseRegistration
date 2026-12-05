namespace CourseRegistration.Core.Enums;

/// <summary>
/// The lifecycle state of a <see cref="Entities.Registration"/> (DESIGN.md §4.1).
/// </summary>
/// <remarks>
/// <see cref="Enrolled"/> and <see cref="Waitlisted"/> are the <b>active</b> states; a learner has at
/// most one active registration per offering. The other three states are terminal and kept as history.
/// </remarks>
public enum RegistrationStatus
{
    /// <summary>The learner holds a seat. Active.</summary>
    Enrolled = 1,

    /// <summary>The learner is in the FIFO waitlist. Active.</summary>
    Waitlisted = 2,

    /// <summary>The learner held a seat and dropped it. Terminal.</summary>
    Dropped = 3,

    /// <summary>The learner left the waitlist before being promoted. Terminal.</summary>
    LeftWaitlist = 4,

    /// <summary>The learner reached the head of the waitlist without the prerequisites, and was removed. Terminal.</summary>
    RemovedIneligible = 5,
}

/// <summary>Helpers for <see cref="RegistrationStatus"/>.</summary>
public static class RegistrationStatusExtensions
{
    /// <summary>Returns <see langword="true"/> for the active states, <see cref="RegistrationStatus.Enrolled"/> and <see cref="RegistrationStatus.Waitlisted"/>.</summary>
    public static bool IsActive(this RegistrationStatus status) =>
        status is RegistrationStatus.Enrolled or RegistrationStatus.Waitlisted;
}
