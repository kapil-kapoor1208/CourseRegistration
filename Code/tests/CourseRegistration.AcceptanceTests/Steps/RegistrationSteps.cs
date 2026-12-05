using System.Net;
using CourseRegistration.AcceptanceTests.Support;

namespace CourseRegistration.AcceptanceTests.Steps;

/// <summary>
/// Enroll and drop actions. <c>Given</c> steps build state through the API and assert that each call did
/// what the scenario assumes; <c>When</c> steps only send the request, for the <c>Then</c> steps to judge.
/// </summary>
[Binding]
public sealed class RegistrationSteps(AcceptanceContext context)
{
    // ---- Given: state built through the API ----

    [Given("{string} is enrolled in {string}")]
    public Task GivenIsEnrolled(string learner, string offering) => EnrollExpectingAsync(learner, offering, "Enrolled");

    [Given("{string} and {string} are enrolled in {string}")]
    public async Task GivenAreEnrolled(string first, string second, string offering)
    {
        await EnrollExpectingAsync(first, offering, "Enrolled");
        await EnrollExpectingAsync(second, offering, "Enrolled");
    }

    [Given("{string} is waitlisted for {string}")]
    public Task GivenIsWaitlisted(string learner, string offering) => EnrollExpectingAsync(learner, offering, "Waitlisted");

    [Given("{string} and {string} are waitlisted for {string} in that order")]
    public async Task GivenTwoAreWaitlisted(string first, string second, string offering)
    {
        await EnrollExpectingAsync(first, offering, "Waitlisted");
        await EnrollExpectingAsync(second, offering, "Waitlisted");
    }

    [Given("{string}, {string} and {string} are waitlisted for {string} in that order")]
    public async Task GivenThreeAreWaitlisted(string first, string second, string third, string offering)
    {
        await EnrollExpectingAsync(first, offering, "Waitlisted");
        await EnrollExpectingAsync(second, offering, "Waitlisted");
        await EnrollExpectingAsync(third, offering, "Waitlisted");
    }

    [Given("{string} has dropped {string}")]
    public async Task GivenHasDropped(string learner, string offering)
    {
        var response = await context.DropAsync(context.Offering(offering), context.Learner(learner).Id, context.Learner(learner).Token);
        Assert.True(response.Status == HttpStatusCode.OK, $"Set-up drop by {learner} failed: {response}");
    }

    [Given("{string} was rejected from {string} for missing prerequisites")]
    public async Task GivenWasRejectedForMissingPrerequisites(string learner, string offering)
    {
        var response = await EnrollSelfAsync(learner, offering);
        Assert.True(response.Status == HttpStatusCode.UnprocessableEntity, $"Expected a 422 for {learner}, got: {response}");
    }

    // ---- When: enroll ----

    [When("{string} requests enrollment in {string}")]
    public Task WhenRequestsEnrollment(string learner, string offering) => EnrollSelfAsync(learner, offering);

    [When("the registrar enrolls {string} in {string}")]
    public Task WhenTheRegistrarEnrolls(string learner, string offering) =>
        context.EnrollAsync(context.Offering(offering), context.Learner(learner).Id, AcceptanceContext.AdminToken);

    [When("{string} requests enrollment of {string} in {string}")]
    public Task WhenRequestsEnrollmentOfAnother(string caller, string learner, string offering) =>
        context.EnrollAsync(context.Offering(offering), context.Learner(learner).Id, context.Learner(caller).Token);

    [When("{string} requests enrollment of learner id {int} in {string}")]
    public Task WhenRequestsEnrollmentOfLearnerId(string caller, int learnerId, string offering) =>
        context.EnrollAsync(context.Offering(offering), learnerId, context.Learner(caller).Token);

    [When("that user requests enrollment of {string} in {string}")]
    public Task WhenThatUserRequestsEnrollment(string learner, string offering) =>
        context.EnrollAsync(
            context.Offering(offering),
            context.Learner(learner).Id,
            context.SignedInUserToken ?? throw new InvalidOperationException("No signed-in user was set up in this scenario."));

    [When("the registrar enrolls {string} in offering id {int}")]
    public Task WhenTheRegistrarEnrollsInOfferingId(string learner, int offeringId) =>
        context.EnrollAsync(offeringId, context.Learner(learner).Id, AcceptanceContext.AdminToken);

    [When("the registrar enrolls learner id {int} in {string}")]
    public Task WhenTheRegistrarEnrollsLearnerId(int learnerId, string offering) =>
        context.EnrollAsync(context.Offering(offering), learnerId, AcceptanceContext.AdminToken);

    /// <summary>Sends the body exactly as written in the feature file, including malformed JSON.</summary>
    [When(@"^the registrar sends the enrollment body (.+) to ""([^""]*)""$")]
    public Task WhenTheRegistrarSendsTheEnrollmentBody(string body, string offering) =>
        context.SendRawAsync(HttpMethod.Post, $"/api/offerings/{context.Offering(offering)}/registrations", $"Bearer {AcceptanceContext.AdminToken}", body);

    // ---- When: drop and view ----

    [When("{string} drops {string}")]
    public Task WhenDrops(string learner, string offering) =>
        context.DropAsync(context.Offering(offering), context.Learner(learner).Id, context.Learner(learner).Token);

    [When("the registrar drops {string} from {string}")]
    public Task WhenTheRegistrarDrops(string learner, string offering) =>
        context.DropAsync(context.Offering(offering), context.Learner(learner).Id, AcceptanceContext.AdminToken);

    [When("{string} requests that {string} is dropped from {string}")]
    public Task WhenRequestsThatAnotherIsDropped(string caller, string learner, string offering) =>
        context.DropAsync(context.Offering(offering), context.Learner(learner).Id, context.Learner(caller).Token);

    [When("the registrar drops {string} from offering id {int}")]
    public Task WhenTheRegistrarDropsFromOfferingId(string learner, int offeringId) =>
        context.DropAsync(offeringId, context.Learner(learner).Id, AcceptanceContext.AdminToken);

    [When("the registrar drops learner id {int} from {string}")]
    public Task WhenTheRegistrarDropsLearnerId(int learnerId, string offering) =>
        context.DropAsync(context.Offering(offering), learnerId, AcceptanceContext.AdminToken);

    [When("the registrar sends a drop request to {string}")]
    public Task WhenTheRegistrarSendsADropRequestTo(string path) =>
        context.SendAsync(HttpMethod.Delete, path, AcceptanceContext.AdminToken);

    [When("{string} views the registration of {string} in {string}")]
    public Task WhenViewsTheRegistration(string caller, string learner, string offering) =>
        context.SendAsync(
            HttpMethod.Get,
            $"/api/offerings/{context.Offering(offering)}/registrations/{context.Learner(learner).Id}",
            context.Learner(caller).Token);

    private Task<ApiResponse> EnrollSelfAsync(string learner, string offering)
    {
        var self = context.Learner(learner);
        return context.EnrollAsync(context.Offering(offering), self.Id, self.Token);
    }

    private async Task EnrollExpectingAsync(string learner, string offering, string expectedStatus)
    {
        var response = await EnrollSelfAsync(learner, offering);
        Assert.True(
            response.Status == HttpStatusCode.Created && response.Json["status"]!.GetValue<string>() == expectedStatus,
            $"Set-up expected {learner} to be {expectedStatus} in {offering}, got: {response}");
    }
}
