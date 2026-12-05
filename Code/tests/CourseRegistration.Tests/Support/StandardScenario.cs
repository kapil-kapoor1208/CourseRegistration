namespace CourseRegistration.Tests.Support;

/// <summary>
/// The common test data of Test_Cases.md: course CS101 (no prerequisites), CS201 (requires CS101),
/// offering CS201-A, and learners Ava, Ben, Cara, Dev and Eli who completed CS101, plus Zed who did not.
/// </summary>
public sealed class StandardScenario
{
    private StandardScenario(ServiceTestHarness harness, int offeringId, IReadOnlyDictionary<string, int> learners)
    {
        Harness = harness;
        OfferingId = offeringId;
        Learners = learners;
    }

    /// <summary>The harness the data lives in.</summary>
    public ServiceTestHarness Harness { get; }

    /// <summary>The id of offering CS201-A.</summary>
    public int OfferingId { get; }

    /// <summary>Learner ids by name.</summary>
    public IReadOnlyDictionary<string, int> Learners { get; }

    /// <summary>Ava's id (eligible).</summary>
    public int Ava => Learners["Ava"];

    /// <summary>Ben's id (eligible).</summary>
    public int Ben => Learners["Ben"];

    /// <summary>Cara's id (eligible).</summary>
    public int Cara => Learners["Cara"];

    /// <summary>Dev's id (eligible).</summary>
    public int Dev => Learners["Dev"];

    /// <summary>Eli's id (eligible).</summary>
    public int Eli => Learners["Eli"];

    /// <summary>Zed's id (no completed courses, so not eligible for CS201).</summary>
    public int Zed => Learners["Zed"];

    /// <summary>Creates the standard data in <paramref name="harness"/>.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="capacity">Capacity of CS201-A; 2 unless a test needs otherwise.</param>
    public static async Task<StandardScenario> CreateAsync(ServiceTestHarness harness, int capacity = 2)
    {
        ArgumentNullException.ThrowIfNull(harness);
        await harness.CreateCourseAsync("CS101");
        await harness.CreateCourseAsync("CS201", "CS101");
        var offeringId = await harness.CreateOfferingAsync("CS201", capacity);

        var learners = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var name in new[] { "Ava", "Ben", "Cara", "Dev", "Eli" })
        {
            learners[name] = await harness.CreateLearnerAsync(name, "CS101");
        }

        learners["Zed"] = await harness.CreateLearnerAsync("Zed");
        return new StandardScenario(harness, offeringId, learners);
    }
}
