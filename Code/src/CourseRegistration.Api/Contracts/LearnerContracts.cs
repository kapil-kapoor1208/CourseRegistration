using System.ComponentModel.DataAnnotations;
using CourseRegistration.Api.Contracts.Validation;

namespace CourseRegistration.Api.Contracts;

/// <summary>Request body of <c>POST /api/learners</c>.</summary>
public sealed class CreateLearnerRequest
{
    /// <summary>Unique email (case-insensitive). Stored trimmed and lower-cased; cannot be changed later.</summary>
    /// <example>learner.a@example.test</example>
    [Required]
    [LearnerEmail]
    public string? Email { get; init; }

    /// <summary>Display name, 1–100 characters.</summary>
    /// <example>Learner A</example>
    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string? DisplayName { get; init; }

    /// <summary>Codes of courses the learner has completed. At most 200, no duplicates.</summary>
    [CourseCodeList(200)]
    public IReadOnlyList<string>? CompletedCourseCodes { get; init; }
}

/// <summary>Request body of <c>PUT /api/learners/{learnerId}/completed-courses</c>.</summary>
public sealed class UpdateCompletedCoursesRequest
{
    /// <summary>The complete new set of completed course codes; may be empty. At most 200, no duplicates.</summary>
    [Required]
    [CourseCodeList(200)]
    public IReadOnlyList<string>? CompletedCourseCodes { get; init; }
}

/// <summary>A learner. Returned only to the learner themself or an Admin.</summary>
/// <param name="Id">The learner id used in URLs.</param>
/// <param name="Email">Normalised (lower-case) email.</param>
/// <param name="DisplayName">Display name.</param>
/// <param name="CompletedCourseCodes">Completed course codes.</param>
public sealed record LearnerResponse(int Id, string Email, string DisplayName, IReadOnlyList<string> CompletedCourseCodes);
