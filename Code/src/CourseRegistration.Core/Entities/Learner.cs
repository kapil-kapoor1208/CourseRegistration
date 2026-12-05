using CourseRegistration.Core.Common;

namespace CourseRegistration.Core.Entities;

/// <summary>
/// A learner, identified by a unique, immutable email (D-011), with the courses they have completed.
/// </summary>
/// <remarks>The only personal data stored is the email and a display name (AS-15).</remarks>
public class Learner
{
    /// <summary>Maximum length of a display name.</summary>
    public const int DisplayNameMaxLength = 100;

    private readonly List<LearnerCompletedCourse> _completedCourses = [];

    /// <summary>Constructor for EF Core materialisation.</summary>
    protected Learner()
    {
        Email = string.Empty;
        DisplayName = string.Empty;
    }

    private Learner(string email, string displayName)
    {
        Email = email;
        DisplayName = displayName;
    }

    /// <summary>Database identity; the <c>learnerId</c> used in URLs.</summary>
    public int Id { get; private set; }

    /// <summary>Trimmed, lower-case, unique email. Cannot change after creation.</summary>
    public string Email { get; private set; }

    /// <summary>Display name.</summary>
    public string DisplayName { get; private set; }

    /// <summary>The completed-course rows of this learner.</summary>
    public IReadOnlyCollection<LearnerCompletedCourse> CompletedCourses => _completedCourses;

    /// <summary>The completed course codes, in ordinal order.</summary>
    public IReadOnlyList<string> CompletedCourseCodes =>
        _completedCourses.Select(c => c.CourseCode).Order(StringComparer.Ordinal).ToList();

    /// <summary>Creates a learner.</summary>
    /// <param name="email">A valid email; it is trimmed and lower-cased.</param>
    /// <param name="displayName">The display name, 1–100 characters after trimming.</param>
    /// <param name="completedCourseCodes">Valid course codes; duplicates (ignoring case) are removed.</param>
    /// <exception cref="ArgumentException">The email or a course code is invalid.</exception>
    public static Learner Create(string email, string displayName, IEnumerable<string> completedCourseCodes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        if (!EmailAddress.TryNormalize(email, out var normalizedEmail))
        {
            throw new ArgumentException("The email address is not valid.", nameof(email));
        }

        var learner = new Learner(normalizedEmail, displayName.Trim());
        learner.ReplaceCompletedCourses(completedCourseCodes);
        return learner;
    }

    /// <summary>
    /// Replaces the whole set of completed courses (US-2.2). Existing enrollments are not affected;
    /// a waitlisted learner who loses eligibility is handled when they reach the head of the queue (A2, A4).
    /// </summary>
    /// <param name="courseCodes">Valid course codes; normalised to upper-case and de-duplicated.</param>
    public void ReplaceCompletedCourses(IEnumerable<string> courseCodes)
    {
        ArgumentNullException.ThrowIfNull(courseCodes);
        var desired = courseCodes.Select(CourseCode.Normalize).ToHashSet(StringComparer.Ordinal);

        // Remove only what is no longer wanted and add only what is new, so EF Core sees a minimal change set.
        _completedCourses.RemoveAll(c => !desired.Contains(c.CourseCode));
        foreach (var code in desired.Where(code => _completedCourses.TrueForAll(c => c.CourseCode != code)))
        {
            _completedCourses.Add(new LearnerCompletedCourse(code));
        }
    }
}
