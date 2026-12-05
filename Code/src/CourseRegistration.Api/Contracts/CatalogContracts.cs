using System.ComponentModel.DataAnnotations;
using CourseRegistration.Api.Contracts.Validation;

namespace CourseRegistration.Api.Contracts;

/// <summary>Request body of <c>POST /api/courses</c>.</summary>
public sealed class CreateCourseRequest
{
    /// <summary>Course code, 2–20 letters, digits or hyphens. Stored and returned upper-case.</summary>
    /// <example>CS201</example>
    [Required]
    [CourseCode]
    public string? Code { get; init; }

    /// <summary>Course title.</summary>
    /// <example>Data Structures</example>
    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string? Title { get; init; }

    /// <summary>
    /// Codes of courses that must be completed first. Each must already exist in the catalog and must
    /// not be the course itself. At most 20, no duplicates.
    /// </summary>
    [CourseCodeList(20)]
    public IReadOnlyList<string>? PrerequisiteCourseCodes { get; init; }
}

/// <summary>A course in the catalog.</summary>
/// <param name="Code">Upper-case course code.</param>
/// <param name="Title">Course title.</param>
/// <param name="PrerequisiteCourseCodes">Codes of the prerequisite courses.</param>
public sealed record CourseResponse(string Code, string Title, IReadOnlyList<string> PrerequisiteCourseCodes);

/// <summary>Request body of <c>POST /api/offerings</c>.</summary>
public sealed class CreateOfferingRequest
{
    /// <summary>The code of an existing course.</summary>
    /// <example>CS201</example>
    [Required]
    [CourseCode]
    public string? CourseCode { get; init; }

    /// <summary>Term label, 1–50 characters.</summary>
    /// <example>2027-Spring</example>
    [Required]
    [StringLength(50, MinimumLength = 1)]
    public string? Term { get; init; }

    /// <summary>Number of seats, 1–1000. Cannot be changed later.</summary>
    /// <example>30</example>
    [Required]
    [Range(1, 1000)]
    public int? Capacity { get; init; }
}

/// <summary>Seat counts of an offering, derived from its registrations.</summary>
/// <param name="Capacity">Number of seats.</param>
/// <param name="EnrolledCount">Number of enrolled learners.</param>
/// <param name="WaitlistCount">Number of waitlisted learners.</param>
/// <param name="SeatsAvailable">Capacity minus enrolled (never negative).</param>
public sealed record SeatCountsResponse(int Capacity, int EnrolledCount, int WaitlistCount, int SeatsAvailable);

/// <summary>An offering of a course, with its current seat counts.</summary>
/// <param name="Id">Offering id.</param>
/// <param name="CourseCode">The course code.</param>
/// <param name="CourseTitle">The course title.</param>
/// <param name="Term">Term label.</param>
/// <param name="PrerequisiteCourseCodes">The course's prerequisite codes.</param>
/// <param name="Seats">Seat counts.</param>
public sealed record OfferingResponse(
    int Id,
    string CourseCode,
    string CourseTitle,
    string Term,
    IReadOnlyList<string> PrerequisiteCourseCodes,
    SeatCountsResponse Seats);
