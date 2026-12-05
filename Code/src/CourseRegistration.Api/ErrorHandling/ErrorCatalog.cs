using System.Text;
using CourseRegistration.Core.Results;

namespace CourseRegistration.Api.ErrorHandling;

/// <summary>
/// The HTTP view of each <see cref="ErrorCode"/>: status code, title, problem <c>type</c> URI and the
/// SCREAMING_SNAKE_CASE name written to the <c>code</c> extension (openapi <c>ErrorCode</c>).
/// </summary>
public static class ErrorCatalog
{
    /// <summary>Base URI of the problem <c>type</c> values. The URIs identify error kinds; they are not resolvable.</summary>
    public const string TypeBaseUri = "https://errors.course-registration.local/";

    /// <summary>Returns the HTTP status code for an error code.</summary>
    public static int StatusCode(ErrorCode code) => code switch
    {
        ErrorCode.ValidationFailed => StatusCodes.Status400BadRequest,
        ErrorCode.Unauthenticated => StatusCodes.Status401Unauthorized,
        ErrorCode.Forbidden => StatusCodes.Status403Forbidden,
        ErrorCode.CourseNotFound or ErrorCode.OfferingNotFound or ErrorCode.LearnerNotFound or ErrorCode.NotRegistered
            => StatusCodes.Status404NotFound,
        ErrorCode.CourseCodeExists or ErrorCode.LearnerEmailExists or ErrorCode.AlreadyEnrolled
            or ErrorCode.AlreadyWaitlisted or ErrorCode.ConcurrencyConflict
            => StatusCodes.Status409Conflict,
        ErrorCode.UnknownPrerequisite or ErrorCode.PrerequisitesNotMet => StatusCodes.Status422UnprocessableEntity,
        _ => StatusCodes.Status500InternalServerError,
    };

    /// <summary>Returns a short, stable title for an error code.</summary>
    public static string Title(ErrorCode code) => code switch
    {
        ErrorCode.ValidationFailed => "One or more validation errors occurred",
        ErrorCode.Unauthenticated => "Authentication required",
        ErrorCode.Forbidden => "Forbidden",
        ErrorCode.CourseNotFound => "Course not found",
        ErrorCode.OfferingNotFound => "Offering not found",
        ErrorCode.LearnerNotFound => "Learner not found",
        ErrorCode.CourseCodeExists => "Course code already exists",
        ErrorCode.LearnerEmailExists => "Learner email already exists",
        ErrorCode.UnknownPrerequisite => "Unknown prerequisite",
        ErrorCode.AlreadyEnrolled => "Learner is already enrolled",
        ErrorCode.AlreadyWaitlisted => "Learner is already on the waitlist",
        ErrorCode.PrerequisitesNotMet => "Prerequisites not met",
        ErrorCode.NotRegistered => "No active registration",
        ErrorCode.ConcurrencyConflict => "Concurrent update conflict",
        _ => "Error",
    };

    /// <summary>Returns the wire name of an error code, for example <c>ALREADY_ENROLLED</c>.</summary>
    public static string WireName(ErrorCode code) => ToSeparated(code.ToString(), '_').ToUpperInvariant();

    /// <summary>Returns the problem <c>type</c> URI of an error code, for example <c>…/already-enrolled</c>.</summary>
    public static string TypeUri(ErrorCode code) =>
        TypeBaseUri + ToSeparated(code.ToString(), '-').ToLowerInvariant();

    /// <summary>Splits a PascalCase name into words joined by <paramref name="separator"/>.</summary>
    private static string ToSeparated(string pascalCase, char separator)
    {
        var builder = new StringBuilder(pascalCase.Length + 4);
        for (var i = 0; i < pascalCase.Length; i++)
        {
            if (i > 0 && char.IsUpper(pascalCase[i]))
            {
                builder.Append(separator);
            }

            builder.Append(pascalCase[i]);
        }

        return builder.ToString();
    }
}
