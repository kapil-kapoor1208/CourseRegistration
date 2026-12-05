using CourseRegistration.Core.Common;

namespace CourseRegistration.Core.Entities;

/// <summary>
/// A course in the catalog, with the course codes a learner must have completed to enroll.
/// </summary>
/// <remarks>Courses are create-and-read only: prerequisites cannot change after creation (D-025).</remarks>
public class Course
{
    private readonly List<CoursePrerequisite> _prerequisites = [];

    /// <summary>Constructor for EF Core materialisation.</summary>
    protected Course()
    {
        Code = string.Empty;
        Title = string.Empty;
    }

    private Course(string code, string title)
    {
        Code = code;
        Title = title;
    }

    /// <summary>Database identity.</summary>
    public int Id { get; private set; }

    /// <summary>Unique, upper-case course code, for example <c>CS201</c>.</summary>
    public string Code { get; private set; }

    /// <summary>Course title.</summary>
    public string Title { get; private set; }

    /// <summary>The prerequisite rows of this course.</summary>
    public IReadOnlyCollection<CoursePrerequisite> Prerequisites => _prerequisites;

    /// <summary>The prerequisite course codes, in ordinal order.</summary>
    public IReadOnlyList<string> PrerequisiteCodes =>
        _prerequisites.Select(p => p.PrerequisiteCode).Order(StringComparer.Ordinal).ToList();

    /// <summary>
    /// Creates a course. The caller has already validated the inputs and checked that every
    /// prerequisite exists in the catalog.
    /// </summary>
    /// <param name="code">A valid course code; it is normalised to upper-case.</param>
    /// <param name="title">The course title.</param>
    /// <param name="prerequisiteCodes">Valid prerequisite codes; duplicates (ignoring case) are removed.</param>
    public static Course Create(string code, string title, IEnumerable<string> prerequisiteCodes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(prerequisiteCodes);

        var course = new Course(CourseCode.Normalize(code), title.Trim());
        foreach (var prerequisite in prerequisiteCodes.Select(CourseCode.Normalize).Distinct(StringComparer.Ordinal))
        {
            course._prerequisites.Add(new CoursePrerequisite(prerequisite));
        }

        return course;
    }
}
