using System.Globalization;
using System.Net;
using CourseRegistration.AcceptanceTests.Support;

namespace CourseRegistration.AcceptanceTests.Steps;

/// <summary>
/// Parallel requests (AC6, D-019). "At the same time" means every request is started, held at a shared
/// barrier, then released together and awaited, so the requests genuinely overlap in the API.
/// </summary>
[Binding]
public sealed class ConcurrencySteps(AcceptanceContext context)
{
    /// <summary>Creates learners "Learner 1" … "Learner N" with no completed courses, each with a token.</summary>
    [Given("{int} eligible learners exist")]
    public async Task GivenNEligibleLearnersExist(int count)
    {
        for (var i = 1; i <= count; i++)
        {
            var email = string.Create(CultureInfo.InvariantCulture, $"learner{i:D3}@example.test");
            var response = await context.SendAsync(HttpMethod.Post, "/api/learners", AcceptanceContext.AdminToken, new
            {
                email,
                displayName = $"Learner {i}",
                completedCourseCodes = Array.Empty<string>(),
            });
            Assert.True(response.Status == HttpStatusCode.Created, $"Creating learner {i} failed: {response}");
            context.NumberedLearners.Add(context.AddLearner($"Learner {i}", response.Json["id"]!.GetValue<int>(), email));
        }
    }

    /// <summary>Enrolls the first <paramref name="count"/> numbered learners one after another, so the order is known.</summary>
    [Given("the first {int} of those learners have requested enrollment in {string} in order")]
    public async Task GivenTheFirstNHaveRequestedEnrollment(int count, string offering)
    {
        foreach (var learner in context.NumberedLearners.Take(count))
        {
            var response = await context.EnrollAsync(context.Offering(offering), learner.Id, learner.Token);
            Assert.True(response.Status == HttpStatusCode.Created, $"Set-up enrollment of {learner.Name} failed: {response}");
        }
    }

    [When("all {int} learners request enrollment in {string} at the same time")]
    public async Task WhenAllRequestEnrollmentTogether(int count, string offering)
    {
        var offeringId = context.Offering(offering);
        Assert.Equal(count, context.NumberedLearners.Count);
        context.ParallelResponses = await RunTogetherAsync(
            context.NumberedLearners.Select(l => (Func<Task<ApiResponse>>)(() => context.EnrollAsync(offeringId, l.Id, l.Token))));
    }

    [When("{string} sends {int} enrollment requests to {string} at the same time")]
    public async Task WhenOneLearnerSendsEnrollmentsTogether(string learner, int count, string offering)
    {
        var self = context.Learner(learner);
        var offeringId = context.Offering(offering);
        context.ParallelResponses = await RunTogetherAsync(
            Enumerable.Range(0, count).Select(_ => (Func<Task<ApiResponse>>)(() => context.EnrollAsync(offeringId, self.Id, self.Token))));
    }

    [When("{string} sends {int} drop requests to {string} at the same time")]
    public async Task WhenOneLearnerSendsDropsTogether(string learner, int count, string offering)
    {
        var self = context.Learner(learner);
        var offeringId = context.Offering(offering);
        context.ParallelResponses = await RunTogetherAsync(
            Enumerable.Range(0, count).Select(_ => (Func<Task<ApiResponse>>)(() => context.DropAsync(offeringId, self.Id, self.Token))));
    }

    /// <summary>
    /// The first <paramref name="drops"/> numbered learners drop while the last <paramref name="enrolls"/>
    /// request enrollment, all released together.
    /// </summary>
    [When("the first {int} learners drop {string} while the remaining {int} learners request enrollment, all at the same time")]
    public async Task WhenDropsAndEnrollmentsRunTogether(int drops, string offering, int enrolls)
    {
        var offeringId = context.Offering(offering);
        var dropping = context.NumberedLearners.Take(drops)
            .Select(l => (Func<Task<ApiResponse>>)(() => context.DropAsync(offeringId, l.Id, l.Token)));
        var enrolling = context.NumberedLearners.Skip(context.NumberedLearners.Count - enrolls)
            .Select(l => (Func<Task<ApiResponse>>)(() => context.EnrollAsync(offeringId, l.Id, l.Token)));
        context.ParallelResponses = await RunTogetherAsync(dropping.Concat(enrolling));

        Assert.All(context.ParallelResponses, r => Assert.True(r.IsSuccess, $"A parallel request failed: {r}"));
    }

    [Then("every request succeeds with status {int}")]
    public void ThenEveryRequestSucceeds(int status) =>
        Assert.All(context.ParallelResponses, r => Assert.True((int)r.Status == status, $"Expected {status}, got: {r}"));

    [Then(@"^exactly (\d+) requests? succeeds? with status (\d+)$")]
    public void ThenExactlyNSucceed(int count, int status) =>
        Assert.Equal(count, context.ParallelResponses.Count(r => (int)r.Status == status));

    [Then("exactly {int} requests are rejected with status {int} and code {string}")]
    public void ThenExactlyNAreRejected(int count, int status, string code) =>
        Assert.Equal(count, context.ParallelResponses.Count(r => (int)r.Status == status && r.ProblemCode == code));

    /// <summary>Starts every request, holds them at a barrier, releases them together and waits for all.</summary>
    private static async Task<ApiResponse[]> RunTogetherAsync(IEnumerable<Func<Task<ApiResponse>>> requests)
    {
        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var running = requests.Select(async send =>
        {
            await barrier.Task;
            return await send();
        }).ToList();

        barrier.SetResult();
        return await Task.WhenAll(running);
    }
}
