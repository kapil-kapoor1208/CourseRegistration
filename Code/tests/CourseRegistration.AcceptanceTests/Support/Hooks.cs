using CourseRegistration.Tests.Support;

namespace CourseRegistration.AcceptanceTests.Support;

/// <summary>Scenario lifecycle (D-030): a fresh host per scenario, and the invariant check after it.</summary>
[Binding]
public sealed class Hooks(AcceptanceContext context)
{
    /// <summary>Starts a new host with an empty InMemory database, so scenarios never share state.</summary>
    [BeforeScenario(Order = 0)]
    public void StartHost() => context.Start();

    /// <summary>
    /// Checks the registration invariants (I1–I5, I8) against the stored data after every scenario, so each
    /// scenario also proves that the state it leaves behind is sound, not only that the responses looked right.
    /// </summary>
    [AfterScenario(Order = 0)]
    public async Task CheckInvariantsAsync()
    {
        var violations = await context.Host.Db(InvariantChecker.FindViolationsAsync);
        Assert.True(violations.Count == 0, "Invariant violations after the scenario:\n" + string.Join("\n", violations));
    }

    /// <summary>Disposes the hosts, after the invariant check has used them.</summary>
    [AfterScenario(Order = 100)]
    public async Task DisposeHostsAsync() => await context.DisposeAsync();
}
