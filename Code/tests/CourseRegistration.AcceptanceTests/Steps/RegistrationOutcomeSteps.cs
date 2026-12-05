using System.Text.Json.Nodes;
using CourseRegistration.AcceptanceTests.Support;

namespace CourseRegistration.AcceptanceTests.Steps;

/// <summary>
/// Assertions on registrations and drop results: the body of the last response, and the stored
/// registrations of a learner, read back through the roster as the registrar.
/// </summary>
[Binding]
public sealed class RegistrationOutcomeSteps(AcceptanceContext context)
{
    private static readonly string[] ActiveStatuses = ["Enrolled", "Waitlisted"];

    // ---- The registration in the last response ----

    [Then("the registration status is {string}")]
    public void ThenTheRegistrationStatusIs(string status) =>
        Assert.Equal(status, Text(context.LastResponse.Json, "status"));

    [Then("the registration status is {string} with waitlist position {int}")]
    public void ThenTheRegistrationStatusIsWithPosition(string status, int position)
    {
        Assert.Equal(status, Text(context.LastResponse.Json, "status"));
        Assert.Equal(position, context.LastResponse.Json["waitlistPosition"]!.GetValue<int>());
    }

    /// <summary>The <c>currentRegistration</c> extension of a 409 duplicate (D-021).</summary>
    [Then("the error shows the current registration status {string}")]
    public void ThenTheErrorShowsTheCurrentStatus(string status) =>
        Assert.Equal(status, Text(CurrentRegistration(), "status"));

    [Then("the error shows the current registration status {string} with waitlist position {int}")]
    public void ThenTheErrorShowsTheCurrentStatusWithPosition(string status, int position)
    {
        var current = CurrentRegistration();
        Assert.Equal(status, Text(current, "status"));
        Assert.Equal(position, current["waitlistPosition"]!.GetValue<int>());
    }

    /// <summary>The <c>missingPrerequisites</c> extension of a 422, in order.</summary>
    [Then("the missing prerequisites are {string}")]
    public void ThenTheMissingPrerequisitesAre(string missing) =>
        Assert.Equal(
            AcceptanceContext.SplitList(missing),
            context.LastResponse.Json["missingPrerequisites"]!.AsArray().Select(code => code!.GetValue<string>()));

    // ---- The drop result in the last response ----

    [Then("the drop result shows previous status {string} and new status {string}")]
    public void ThenTheDropResultShowsStatuses(string previous, string next)
    {
        Assert.Equal(previous, Text(context.LastResponse.Json, "previousStatus"));
        Assert.Equal(next, Text(context.LastResponse.Json, "newStatus"));
    }

    [Then("the drop result shows no learner was promoted")]
    public void ThenNoLearnerWasPromoted() => Assert.Null(context.LastResponse.Json["promoted"]);

    [Then("the drop result shows {string} was promoted")]
    public void ThenLearnerWasPromoted(string learner)
    {
        var promoted = context.LastResponse.Json["promoted"];
        Assert.NotNull(promoted);
        Assert.Equal(learner, context.NameOf(promoted["learnerId"]!.GetValue<int>()));
    }

    [Then("the drop result shows no learners were skipped")]
    public void ThenNoLearnersWereSkipped() => Assert.Empty(context.LastResponse.Json["skipped"]!.AsArray());

    /// <summary>Compares the skipped learners in queue order (columns: learner, reason, missingPrerequisites).</summary>
    [Then("the drop result shows these learners were skipped:")]
    public void ThenTheseLearnersWereSkipped(DataTable expected)
    {
        ArgumentNullException.ThrowIfNull(expected);
        var actual = context.LastResponse.Json["skipped"]!.AsArray()
            .Select(s => $"{context.NameOf(s!["learnerId"]!.GetValue<int>())} {Text(s, "reason")} {string.Join(", ", s["missingPrerequisites"]!.AsArray().Select(c => c!.GetValue<string>()))}")
            .ToList();
        var wanted = expected.Rows.Select(r => $"{r["learner"]} {r["reason"]} {r["missingPrerequisites"]}").ToList();
        Assert.Equal(wanted, actual);
    }

    // ---- Stored registrations of one learner ----

    [Then("{string} is enrolled in {string}")]
    public async Task ThenIsEnrolled(string learner, string offering) =>
        Assert.Equal(["Enrolled"], (await ActiveRowsAsync(learner, offering)).Select(r => Text(r, "status")));

    [Then("{string} has no active registration in {string}")]
    public async Task ThenHasNoActiveRegistration(string learner, string offering) =>
        Assert.Empty(await ActiveRowsAsync(learner, offering));

    [Then("{string} has exactly one active registration in {string}")]
    public async Task ThenHasExactlyOneActiveRegistration(string learner, string offering) =>
        Assert.Single(await ActiveRowsAsync(learner, offering));

    /// <summary>The status of the learner's latest registration in the offering.</summary>
    [Then("{string} has registration status {string} in {string}")]
    public async Task ThenHasRegistrationStatus(string learner, string status, string offering)
    {
        var latest = (await HistoryAsync(learner, offering)).LastOrDefault();
        Assert.NotNull(latest);
        Assert.Equal(status, Text(latest, "status"));
    }

    /// <summary>All of the learner's registrations in the offering, oldest first (column: status).</summary>
    [Then("the registration history of {string} in {string} is:")]
    public async Task ThenTheRegistrationHistoryIs(string learner, string offering, DataTable expected)
    {
        ArgumentNullException.ThrowIfNull(expected);
        Assert.Equal(
            expected.Rows.Select(r => r["status"]),
            (await HistoryAsync(learner, offering)).Select(r => Text(r, "status")));
    }

    private JsonNode CurrentRegistration() =>
        context.LastResponse.Json["currentRegistration"] ?? throw new InvalidOperationException($"No currentRegistration in: {context.LastResponse}");

    private async Task<List<JsonNode>> HistoryAsync(string learner, string offering)
    {
        var learnerId = context.Learner(learner).Id;
        return (await context.RosterAsync(context.Offering(offering)))
            .Select(r => r!)
            .Where(r => r["learnerId"]!.GetValue<int>() == learnerId)
            .OrderBy(r => r["id"]!.GetValue<int>())
            .ToList();
    }

    private async Task<List<JsonNode>> ActiveRowsAsync(string learner, string offering) =>
        (await HistoryAsync(learner, offering)).Where(r => ActiveStatuses.Contains(Text(r, "status"))).ToList();

    private static string Text(JsonNode node, string property) => node[property]!.GetValue<string>();
}
