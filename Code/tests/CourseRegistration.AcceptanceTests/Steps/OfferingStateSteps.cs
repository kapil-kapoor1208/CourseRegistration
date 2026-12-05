using CourseRegistration.AcceptanceTests.Support;

namespace CourseRegistration.AcceptanceTests.Steps;

/// <summary>
/// Assertions on an offering as a whole: seat counts, the ordered waitlist, the enrolled set, and the
/// "nothing changed" check that every rejected request must pass (AC5).
/// </summary>
[Binding]
public sealed class OfferingStateSteps(AcceptanceContext context)
{
    /// <summary>Records the stored state of the offering (capacity, queue counter, version, every registration row).</summary>
    [Given("I record the state of {string}")]
    public async Task GivenIRecordTheState(string offering) =>
        context.RecordedState = await context.SnapshotAsync(context.Offering(offering));

    [Then("the state of {string} is unchanged")]
    public async Task ThenTheStateIsUnchanged(string offering)
    {
        var recorded = context.RecordedState ?? throw new InvalidOperationException("The state was not recorded first.");
        Assert.Equal(recorded, await context.SnapshotAsync(context.Offering(offering)));
    }

    [Then("{string} has {int} enrolled, {int} waitlisted and {int} seat(s) available")]
    public async Task ThenTheOfferingHasCounts(string offering, int enrolled, int waitlisted, int available)
    {
        var seats = (await context.ReadAsAdminAsync($"/api/offerings/{context.Offering(offering)}"))["seats"]!;
        Assert.Equal(
            (enrolled, waitlisted, available),
            (seats["enrolledCount"]!.GetValue<int>(), seats["waitlistCount"]!.GetValue<int>(), seats["seatsAvailable"]!.GetValue<int>()));
    }

    /// <summary>Compares the whole waitlist, in order (columns: position, learner).</summary>
    [Then("the waitlist for {string} is:")]
    public async Task ThenTheWaitlistIs(string offering, DataTable expected)
    {
        ArgumentNullException.ThrowIfNull(expected);
        Assert.Equal(
            expected.Rows.Select(r => $"{r["position"]} {r["learner"]}"),
            (await WaitlistAsync(offering)).Select(e => $"{e.Position} {context.NameOf(e.LearnerId)}"));
    }

    [Then("the waitlist for {string} is empty")]
    public async Task ThenTheWaitlistIsEmpty(string offering) => Assert.Empty(await WaitlistAsync(offering));

    /// <summary>The enrolled set, as a comma-separated list of names in any order.</summary>
    [Then("the enrolled learners in {string} are {string}")]
    public async Task ThenTheEnrolledLearnersAre(string offering, string learners) =>
        Assert.Equal(
            AcceptanceContext.SplitList(learners).Order(StringComparer.Ordinal),
            (await EnrolledIdsAsync(offering)).Select(context.NameOf).Order(StringComparer.Ordinal));

    /// <summary>The enrolled set is exactly the numbered learners <paramref name="from"/> to <paramref name="to"/>.</summary>
    [Then("the enrolled learners in {string} are learners {int} to {int}")]
    public async Task ThenTheEnrolledLearnersAreTheRange(string offering, int from, int to) =>
        Assert.Equal(
            context.NumberedLearners.Skip(from - 1).Take(to - from + 1).Select(l => l.Id).Order(),
            (await EnrolledIdsAsync(offering)).Order());

    [Then("exactly {int} learners are enrolled in {string}")]
    public async Task ThenExactlyNAreEnrolled(int expected, string offering) =>
        Assert.Equal(expected, (await EnrolledIdsAsync(offering)).Count);

    /// <summary>The waitlist holds exactly positions <paramref name="from"/> to <paramref name="to"/>: no gaps, no duplicates.</summary>
    [Then("exactly {int} learners are waitlisted for {string} with positions {int} to {int} and no gaps")]
    public async Task ThenExactlyNAreWaitlisted(int expected, string offering, int from, int to)
    {
        var waitlist = await WaitlistAsync(offering);
        Assert.Equal(expected, waitlist.Count);
        Assert.Equal(Enumerable.Range(from, to - from + 1), waitlist.Select(e => e.Position));
        Assert.Equal(waitlist.Count, waitlist.Select(e => e.LearnerId).Distinct().Count());
    }

    [Then("no learner has more than one active registration in {string}")]
    public async Task ThenNoLearnerHasMoreThanOneActiveRegistration(string offering)
    {
        var active = (await context.RosterAsync(context.Offering(offering)))
            .Where(r => r!["status"]!.GetValue<string>() is "Enrolled" or "Waitlisted")
            .GroupBy(r => r!["learnerId"]!.GetValue<int>());
        Assert.All(active, group => Assert.Single(group));
    }

    private async Task<List<(int Position, int LearnerId)>> WaitlistAsync(string offering) =>
        (await context.ReadAsAdminAsync($"/api/offerings/{context.Offering(offering)}/waitlist"))["entries"]!.AsArray()
            .Select(e => (e!["position"]!.GetValue<int>(), e["learnerId"]!.GetValue<int>()))
            .ToList();

    private async Task<List<int>> EnrolledIdsAsync(string offering) =>
        (await context.RosterAsync(context.Offering(offering), "Enrolled"))
            .Select(r => r!["learnerId"]!.GetValue<int>())
            .ToList();
}
