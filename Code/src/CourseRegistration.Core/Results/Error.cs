namespace CourseRegistration.Core.Results;

/// <summary>
/// A business or validation failure, returned inside a <see cref="Result{T}"/> instead of being thrown.
/// </summary>
/// <param name="Code">The machine-readable error code.</param>
/// <param name="Message">A human-readable explanation, safe to return to the caller (no personal data).</param>
public sealed record Error(ErrorCode Code, string Message)
{
    /// <summary>Field-level validation messages, keyed by field name. Set for <see cref="ErrorCode.ValidationFailed"/>.</summary>
    public IReadOnlyDictionary<string, string[]>? ValidationErrors { get; init; }

    /// <summary>The prerequisite codes the learner is missing. Set for <see cref="ErrorCode.PrerequisitesNotMet"/>.</summary>
    public IReadOnlyList<string>? MissingPrerequisites { get; init; }

    /// <summary>
    /// The caller's current state that caused the error, for example the existing registration for
    /// <see cref="ErrorCode.AlreadyEnrolled"/>. The type is chosen by the layer that raises the error.
    /// </summary>
    public object? CurrentState { get; init; }

    /// <summary>Creates a <see cref="ErrorCode.ValidationFailed"/> error for a single field.</summary>
    /// <param name="field">The field name, as it appears in the request (camelCase).</param>
    /// <param name="message">What is wrong with the field.</param>
    public static Error Validation(string field, string message) =>
        new(ErrorCode.ValidationFailed, "One or more validation errors occurred.")
        {
            ValidationErrors = new Dictionary<string, string[]>(StringComparer.Ordinal) { [field] = [message] },
        };

    /// <summary>Creates a <see cref="ErrorCode.ValidationFailed"/> error from several field messages.</summary>
    /// <param name="errors">Messages keyed by field name.</param>
    public static Error Validation(IReadOnlyDictionary<string, string[]> errors) =>
        new(ErrorCode.ValidationFailed, "One or more validation errors occurred.") { ValidationErrors = errors };
}
