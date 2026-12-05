namespace CourseRegistration.Core.Entities;

/// <summary>
/// A run of a <see cref="Course"/> in a term, with a fixed number of seats.
/// </summary>
/// <remarks>
/// <para>
/// Seat and waitlist counts are <b>not</b> stored: they are derived from the offering's
/// <see cref="Registration"/> rows (D-018), so they cannot drift.
/// </para>
/// <para>
/// <see cref="Version"/> is the optimistic concurrency token. Every enroll or drop calls
/// <see cref="MarkChanged"/>, so two writers that loaded the same version cannot both commit (D-019).
/// </para>
/// </remarks>
public class Offering
{
    /// <summary>The smallest capacity an offering may have.</summary>
    public const int MinCapacity = 1;

    /// <summary>The largest capacity an offering may have.</summary>
    public const int MaxCapacity = 1000;

    /// <summary>Maximum length of a term label.</summary>
    public const int TermMaxLength = 50;

    /// <summary>Constructor for EF Core materialisation.</summary>
    protected Offering()
    {
        Term = string.Empty;
    }

    private Offering(Course course, string term, int capacity)
    {
        Course = course;
        CourseId = course.Id;
        Term = term;
        Capacity = capacity;
        NextQueueNumber = 1;
        Version = 0;
    }

    /// <summary>Database identity.</summary>
    public int Id { get; private set; }

    /// <summary>The course offered.</summary>
    public int CourseId { get; private set; }

    /// <summary>The course offered (loaded with its prerequisites by the repository).</summary>
    public Course? Course { get; private set; }

    /// <summary>Term label, for example <c>2027-Spring</c>.</summary>
    public string Term { get; private set; }

    /// <summary>Number of seats, 1–1000. Immutable after creation (D-025).</summary>
    public int Capacity { get; private set; }

    /// <summary>The queue number the next waitlisted learner receives. Starts at 1 and only increases.</summary>
    public long NextQueueNumber { get; private set; }

    /// <summary>Optimistic concurrency token, incremented by every enroll and drop.</summary>
    public int Version { get; private set; }

    /// <summary>Creates an offering of <paramref name="course"/>.</summary>
    /// <param name="course">The course, already persisted or tracked.</param>
    /// <param name="term">The term label, 1–50 characters after trimming.</param>
    /// <param name="capacity">The number of seats, 1–1000.</param>
    /// <exception cref="ArgumentOutOfRangeException">The capacity or term is out of range.</exception>
    public static Offering Create(Course course, string term, int capacity)
    {
        ArgumentNullException.ThrowIfNull(course);
        ArgumentException.ThrowIfNullOrWhiteSpace(term);
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, MinCapacity);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(capacity, MaxCapacity);

        var trimmedTerm = term.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(trimmedTerm.Length, TermMaxLength, nameof(term));

        return new Offering(course, trimmedTerm, capacity);
    }

    /// <summary>Returns <see langword="true"/> when another learner can be enrolled.</summary>
    /// <param name="enrolledCount">The number of <c>Enrolled</c> registrations right now.</param>
    public bool HasFreeSeat(int enrolledCount) => enrolledCount < Capacity;

    /// <summary>Returns the number of free seats; never negative.</summary>
    /// <param name="enrolledCount">The number of <c>Enrolled</c> registrations right now.</param>
    public int SeatsAvailable(int enrolledCount) => Math.Max(0, Capacity - enrolledCount);

    /// <summary>
    /// Issues the next FIFO queue number. Numbers are unique and strictly increasing per offering,
    /// so waitlist order never depends on clocks or identity columns (invariant I5).
    /// </summary>
    public long IssueQueueNumber() => NextQueueNumber++;

    /// <summary>Increments <see cref="Version"/>. Called once by every enroll and drop.</summary>
    public void MarkChanged() => Version++;
}
