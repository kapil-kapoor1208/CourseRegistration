namespace CourseRegistration.Core.Entities;

/// <summary>
/// One prerequisite of a <see cref="Course"/>: a course code the learner must have completed.
/// </summary>
public class CoursePrerequisite
{
    /// <summary>Constructor for EF Core materialisation.</summary>
    protected CoursePrerequisite()
    {
        PrerequisiteCode = string.Empty;
    }

    internal CoursePrerequisite(string prerequisiteCode)
    {
        PrerequisiteCode = prerequisiteCode;
    }

    /// <summary>The course that has this prerequisite.</summary>
    public int CourseId { get; private set; }

    /// <summary>The required course code, upper-case.</summary>
    public string PrerequisiteCode { get; private set; }
}
