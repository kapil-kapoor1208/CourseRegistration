using CourseRegistration.Api.Contracts;
using CourseRegistration.Core.Results;
using CourseRegistration.Service.Registrations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CourseRegistration.Api.ErrorHandling;

/// <summary>
/// Builds RFC 9457 problem details for every error the API returns, so all of them share one shape:
/// <c>type</c>, <c>title</c>, <c>status</c>, <c>detail</c>, <c>instance</c> and the <c>code</c> extension,
/// plus <c>errors</c>, <c>missingPrerequisites</c> or <c>currentRegistration</c> where relevant (D-021).
/// </summary>
public static class ProblemFactory
{
    /// <summary>The media type of every error response.</summary>
    public const string ProblemJson = "application/problem+json";

    /// <summary>Builds the problem for a Service-layer <see cref="Error"/>.</summary>
    /// <param name="error">The error.</param>
    /// <param name="httpContext">The current request, used for <c>instance</c>.</param>
    public static ProblemDetails FromError(Error error, HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(error);

        var problem = error.ValidationErrors is { Count: > 0 } errors
            ? new ValidationProblemDetails(errors.ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal))
            : new ProblemDetails();

        Fill(problem, error.Code, error.Message, httpContext);

        if (error.MissingPrerequisites is { } missing)
        {
            problem.Extensions["missingPrerequisites"] = missing;
        }

        if (error.CurrentState is RegistrationView current)
        {
            problem.Extensions["currentRegistration"] = current.ToResponse();
        }

        return problem;
    }

    /// <summary>Builds a problem for an error code with a custom detail message.</summary>
    /// <param name="code">The error code.</param>
    /// <param name="detail">The explanation, safe to return to the caller.</param>
    /// <param name="httpContext">The current request, used for <c>instance</c>.</param>
    public static ProblemDetails Create(ErrorCode code, string? detail, HttpContext httpContext)
    {
        var problem = new ProblemDetails();
        Fill(problem, code, detail, httpContext);
        return problem;
    }

    /// <summary>
    /// Builds the <c>VALIDATION_FAILED</c> problem for model-binding and data-annotation failures,
    /// including malformed JSON, unknown properties and malformed route ids (D-031).
    /// </summary>
    /// <param name="modelState">The invalid model state.</param>
    /// <param name="httpContext">The current request.</param>
    public static ValidationProblemDetails FromModelState(ModelStateDictionary modelState, HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(modelState);

        // System.Text.Json reports body errors with a JSON path such as "$.learnerId"; strip the "$." so
        // field names match the request properties. An empty key means the body as a whole.
        var errors = modelState
            .Where(entry => entry.Value is { Errors.Count: > 0 })
            .GroupBy(entry => NormalizeKey(entry.Key), StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.SelectMany(entry => entry.Value!.Errors)
                    .Select(e => string.IsNullOrEmpty(e.ErrorMessage) ? "The value is not valid." : e.ErrorMessage)
                    .ToArray(),
                StringComparer.Ordinal);

        var problem = new ValidationProblemDetails(errors);
        Fill(problem, ErrorCode.ValidationFailed, "The request is not valid. See 'errors' for details.", httpContext);
        return problem;
    }

    /// <summary>Wraps a problem in an action result with the right status and media type.</summary>
    public static ObjectResult ToActionResult(ProblemDetails problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        var result = new ObjectResult(problem) { StatusCode = problem.Status };
        result.ContentTypes.Add(ProblemJson);
        return result;
    }

    private static void Fill(ProblemDetails problem, ErrorCode code, string? detail, HttpContext httpContext)
    {
        problem.Type = ErrorCatalog.TypeUri(code);
        problem.Title = ErrorCatalog.Title(code);
        problem.Status = ErrorCatalog.StatusCode(code);
        problem.Detail = detail;
        problem.Instance = httpContext?.Request.Path.Value;
        problem.Extensions["code"] = ErrorCatalog.WireName(code);
    }

    private static string NormalizeKey(string key)
    {
        if (key.StartsWith("$.", StringComparison.Ordinal))
        {
            key = key[2..];
        }
        else if (key == "$")
        {
            key = string.Empty;
        }

        return key.Length > 0 ? char.ToLowerInvariant(key[0]) + key[1..] : "body";
    }
}
