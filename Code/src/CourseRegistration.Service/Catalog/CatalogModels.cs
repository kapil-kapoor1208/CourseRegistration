namespace CourseRegistration.Service.Catalog;

/// <summary>Input for creating a course.</summary>
/// <param name="Code">Course code, 2–20 letters, digits or hyphens; stored upper-case.</param>
/// <param name="Title">Course title, 1–200 characters.</param>
/// <param name="PrerequisiteCourseCodes">Codes of existing courses that must be completed first; may be empty.</param>
public sealed record CreateCourseCommand(string? Code, string? Title, IReadOnlyCollection<string>? PrerequisiteCourseCodes);

/// <summary>Input for creating an offering.</summary>
/// <param name="CourseCode">The code of an existing course.</param>
/// <param name="Term">Term label, 1–50 characters.</param>
/// <param name="Capacity">Number of seats, 1–1000.</param>
public sealed record CreateOfferingCommand(string? CourseCode, string? Term, int Capacity);

/// <summary>A course as returned to callers.</summary>
/// <param name="Code">Upper-case course code.</param>
/// <param name="Title">Course title.</param>
/// <param name="PrerequisiteCourseCodes">Prerequisite codes in ordinal order.</param>
public sealed record CourseView(string Code, string Title, IReadOnlyList<string> PrerequisiteCourseCodes);

/// <summary>Seat counts of an offering, derived from its registrations (D-018).</summary>
/// <param name="Capacity">Number of seats.</param>
/// <param name="EnrolledCount">Number of enrolled learners.</param>
/// <param name="WaitlistCount">Number of waitlisted learners.</param>
/// <param name="SeatsAvailable">Capacity minus enrolled, never negative.</param>
public sealed record SeatCounts(int Capacity, int EnrolledCount, int WaitlistCount, int SeatsAvailable);

/// <summary>An offering as returned to callers.</summary>
/// <param name="Id">Offering id.</param>
/// <param name="CourseCode">The course code.</param>
/// <param name="CourseTitle">The course title.</param>
/// <param name="Term">Term label.</param>
/// <param name="PrerequisiteCourseCodes">The course's prerequisite codes.</param>
/// <param name="Seats">Current seat counts.</param>
public sealed record OfferingView(
    int Id,
    string CourseCode,
    string CourseTitle,
    string Term,
    IReadOnlyList<string> PrerequisiteCourseCodes,
    SeatCounts Seats);
