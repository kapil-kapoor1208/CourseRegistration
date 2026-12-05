using System.Net;
using CourseRegistration.AcceptanceTests.Support;
using CourseRegistration.Core.Common;
using Microsoft.EntityFrameworkCore;

namespace CourseRegistration.AcceptanceTests.Steps;

/// <summary>Learners, their completed courses, and signed-in identities (D-011, D-014).</summary>
[Binding]
public sealed class LearnerSteps(AcceptanceContext context)
{
    /// <summary>Creates each learner in the table (columns: name, email, completedCourses) and issues their token.</summary>
    [Given("the following learners exist:")]
    public async Task GivenTheFollowingLearnersExist(DataTable learners)
    {
        ArgumentNullException.ThrowIfNull(learners);
        foreach (var row in learners.Rows)
        {
            await CreateLearnerAsync(row["name"], row["email"], row["completedCourses"]);
        }
    }

    [Given("a learner {string} with email {string} who has completed {string}")]
    public Task GivenALearner(string name, string email, string completed) => CreateLearnerAsync(name, email, completed);

    /// <summary>Replaces the learner's completed courses as the registrar; an empty string clears them.</summary>
    [Given("the registrar sets the completed courses of {string} to {string}")]
    [When("the registrar sets the completed courses of {string} to {string}")]
    public async Task SetCompletedCourses(string learner, string completed)
    {
        var response = await context.SendAsync(
            HttpMethod.Put,
            $"/api/learners/{context.Learner(learner).Id}/completed-courses",
            AcceptanceContext.AdminToken,
            new { completedCourseCodes = AcceptanceContext.SplitList(completed) });
        Assert.True(response.Status == HttpStatusCode.OK, $"Setting the completed courses of {learner} failed: {response}");
    }

    /// <summary>Issues a token for an identity that may or may not have a learner record ("that user").</summary>
    [Given("a signed-in user with email {string} and role {string}")]
    [Given("a signed-in user with email {string} and role {string} who has no learner record")]
    public void GivenASignedInUser(string email, string role) =>
        context.SignedInUserToken = context.Tokens.Issue(context.Host.Services, email, role);

    /// <summary>Creates a learner as the registrar; the response is kept for the <c>Then</c> steps.</summary>
    [When("the registrar creates a learner {string} with email {string}")]
    public async Task WhenTheRegistrarCreatesALearner(string name, string email)
    {
        var response = await context.SendAsync(HttpMethod.Post, "/api/learners", AcceptanceContext.AdminToken, new
        {
            email,
            displayName = name,
            completedCourseCodes = Array.Empty<string>(),
        });

        if (response.Status == HttpStatusCode.Created)
        {
            context.AddLearner(name, response.Json["id"]!.GetValue<int>(), response.Json["email"]!.GetValue<string>());
        }
    }

    [When("the registrar looks up the learner with email {string}")]
    public Task WhenTheRegistrarLooksUpTheLearner(string email) =>
        context.SendAsync(HttpMethod.Get, $"/api/learners?email={Uri.EscapeDataString(email)}", AcceptanceContext.AdminToken);

    [When("{string} views their own learner record")]
    public Task WhenLearnerViewsTheirOwnRecord(string learner) =>
        context.SendAsync(HttpMethod.Get, "/api/learners/me", context.Learner(learner).Token);

    [When("that user views their own learner record")]
    public Task WhenThatUserViewsTheirOwnRecord() =>
        context.SendAsync(HttpMethod.Get, "/api/learners/me", SignedInUserToken());

    [When("{string} views the learner profile of {string}")]
    public Task WhenLearnerViewsTheProfileOf(string caller, string learner) =>
        context.SendAsync(HttpMethod.Get, $"/api/learners/{context.Learner(learner).Id}", context.Learner(caller).Token);

    [Then("the learner record has email {string}")]
    public void ThenTheLearnerRecordHasEmail(string email) =>
        Assert.Equal(email, context.LastResponse.Json["email"]!.GetValue<string>());

    /// <summary>Counts stored learners with the email, ignoring case, straight from the database.</summary>
    [Then("exactly {int} learner has the email {string}")]
    public async Task ThenExactlyNLearnersHaveTheEmail(int expected, string email)
    {
        var normalized = EmailAddress.Canonicalize(email);
        var count = await context.Host.Db(db => db.Learners.CountAsync(l => l.Email == normalized));
        Assert.Equal(expected, count);
    }

    [Then("the lookup returns exactly the learner {string}")]
    public void ThenTheLookupReturnsExactlyTheLearner(string learner)
    {
        var results = context.LastResponse.Json.AsArray();
        var match = Assert.Single(results);
        Assert.Equal(context.Learner(learner).Id, match!["id"]!.GetValue<int>());
    }

    [Then("the lookup returns no learners")]
    public void ThenTheLookupReturnsNoLearners() => Assert.Empty(context.LastResponse.Json.AsArray());

    private async Task CreateLearnerAsync(string name, string email, string completed)
    {
        var response = await context.SendAsync(HttpMethod.Post, "/api/learners", AcceptanceContext.AdminToken, new
        {
            email,
            displayName = name,
            completedCourseCodes = AcceptanceContext.SplitList(completed),
        });
        Assert.True(response.Status == HttpStatusCode.Created, $"Creating learner {name} failed: {response}");
        context.AddLearner(name, response.Json["id"]!.GetValue<int>(), email);
    }

    private string SignedInUserToken() =>
        context.SignedInUserToken ?? throw new InvalidOperationException("No signed-in user was set up in this scenario.");
}
