namespace CourseRegistration.Core.Results;

/// <summary>
/// Machine-readable error codes returned in the ProblemDetails <c>code</c> extension
/// (openapi <c>ErrorCode</c>). The API writes each one in SCREAMING_SNAKE_CASE, for example
/// <see cref="AlreadyEnrolled"/> becomes <c>ALREADY_ENROLLED</c>.
/// </summary>
public enum ErrorCode
{
    /// <summary>The request is malformed or a field is invalid. HTTP 400.</summary>
    ValidationFailed,

    /// <summary>The bearer token is missing, malformed, unknown or expired. HTTP 401.</summary>
    Unauthenticated,

    /// <summary>The caller lacks the required role, or targeted another learner. HTTP 403.</summary>
    Forbidden,

    /// <summary>No course has the given code. HTTP 404.</summary>
    CourseNotFound,

    /// <summary>No offering has the given id. HTTP 404.</summary>
    OfferingNotFound,

    /// <summary>No learner has the given id or email. HTTP 404.</summary>
    LearnerNotFound,

    /// <summary>A course with this code already exists. HTTP 409.</summary>
    CourseCodeExists,

    /// <summary>A learner with this email already exists. HTTP 409.</summary>
    LearnerEmailExists,

    /// <summary>A prerequisite code is not in the catalog, or is the course itself. HTTP 422.</summary>
    UnknownPrerequisite,

    /// <summary>The learner already holds a seat in this offering. HTTP 409.</summary>
    AlreadyEnrolled,

    /// <summary>The learner is already on this offering's waitlist. HTTP 409.</summary>
    AlreadyWaitlisted,

    /// <summary>The learner has not completed every prerequisite. HTTP 422.</summary>
    PrerequisitesNotMet,

    /// <summary>The learner has no active registration in this offering. HTTP 404.</summary>
    NotRegistered,

    /// <summary>A concurrent write won repeatedly and the bounded retries were exhausted. HTTP 409.</summary>
    ConcurrencyConflict,
}
