namespace CourseRegistration.Core.Entities;

/// <summary>
/// One course a <see cref="Learner"/> has completed. Codes are free text: a learner may have
/// completed courses that are not in this catalog.
/// </summary>
public class LearnerCompletedCourse
{
    /// <summary>Constructor for EF Core materialisation.</summary>
    protected LearnerCompletedCourse()
    {
        CourseCode = string.Empty;
    }

    internal LearnerCompletedCourse(string courseCode)
    {
        CourseCode = courseCode;
    }

    /// <summary>The learner who completed the course.</summary>
    public int LearnerId { get; private set; }

    /// <summary>The completed course code, upper-case.</summary>
    public string CourseCode { get; private set; }
}
