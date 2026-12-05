namespace CourseRegistration.Tests.Support;

/// <summary>
/// A deterministic <see cref="TimeProvider"/>: starts at a fixed instant and, optionally, advances one
/// second on every read so timestamps are distinct and ordered.
/// </summary>
public sealed class TestClock(DateTimeOffset start, bool advanceOnRead = true) : TimeProvider
{
    /// <summary>The instant every <see cref="TestClock"/> starts from unless told otherwise.</summary>
    public static readonly DateTimeOffset DefaultStart = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    private long _ticks = start.UtcTicks;

    /// <summary>Creates a clock that starts at <see cref="DefaultStart"/>.</summary>
    public TestClock()
        : this(DefaultStart)
    {
    }

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow()
    {
        var ticks = advanceOnRead
            ? Interlocked.Add(ref _ticks, TimeSpan.TicksPerSecond) - TimeSpan.TicksPerSecond
            : Interlocked.Read(ref _ticks);
        return new DateTimeOffset(ticks, TimeSpan.Zero);
    }
}
