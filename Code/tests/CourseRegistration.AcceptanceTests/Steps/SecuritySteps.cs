using System.Text.RegularExpressions;
using CourseRegistration.AcceptanceTests.Support;
using CourseRegistration.Tests.Support;

namespace CourseRegistration.AcceptanceTests.Steps;

/// <summary>
/// Authentication and authorization (D-012, D-013, D-014): malformed credentials, the Production host,
/// and the registrar-only operations.
/// </summary>
[Binding]
public sealed partial class SecuritySteps(AcceptanceContext context)
{
    /// <summary>Sends the enrollment with the <c>Authorization</c> header exactly as written; empty means no header.</summary>
    [When("an enrollment request for {string} in {string} is sent with the authorization header {string}")]
    public Task WhenAnEnrollmentRequestIsSentWithTheHeader(string learner, string offering, string header) =>
        context.SendRawAsync(
            HttpMethod.Post,
            $"/api/offerings/{context.Offering(offering)}/registrations",
            header,
            $$"""{"learnerId": {{context.Learner(learner).Id}}}""");

    /// <summary>Starts a Production host whose JWTs are signed by a local test key (DESIGN.md §10.1).</summary>
    [Given("the API is running in the {string} environment with a test identity provider")]
    public void GivenTheApiIsRunningInProduction(string environment)
    {
        Assert.Equal("Production", environment);
        context.ProductionApi = ProductionHost.Create();
    }

    [When("a client sends a request with the development token {string}")]
    public async Task WhenAClientSendsADevelopmentToken(string token)
    {
        var host = context.ProductionApi ?? throw new InvalidOperationException("No Production host is running.");
        using var client = host.CreateClient(token);
        using var message = await client.GetAsync(new Uri("/api/courses", UriKind.Relative));
        context.LastResponse = await ApiResponse.ReadAsync(message);
    }

    /// <summary>Tries to start a Production host with Development tokens configured, and keeps the failure.</summary>
    [When("the API is started in the {string} environment with development tokens configured")]
    public void WhenTheApiIsStartedWithDevelopmentTokens(string environment)
    {
        Assert.Equal("Production", environment);
        context.ProductionApi = ProductionHost.Create(new Dictionary<string, string?>
        {
            ["Authentication:DevTokens:0:Token"] = "dev-admin-token",
            ["Authentication:DevTokens:0:Email"] = "registrar@example.test",
            ["Authentication:DevTokens:0:Roles:0"] = "Admin",
        });

        try
        {
            _ = context.ProductionApi.Services;
        }
        catch (Exception error) when (error is InvalidOperationException or AggregateException)
        {
            context.StartupError = error;
        }
    }

    [Then("startup fails with a configuration error mentioning {string}")]
    public void ThenStartupFails(string text)
    {
        Assert.NotNull(context.StartupError);
        var messages = new List<string>();
        for (var error = context.StartupError; error is not null; error = error.InnerException)
        {
            messages.Add(error.Message);
        }

        Assert.Contains(messages, message => message.Contains(text, StringComparison.Ordinal));
    }

    [When(@"^""([^""]*)"" attempts to (.+)$")]
    public Task WhenLearnerAttempts(string learner, string operation) =>
        AttemptAsync(context.Learner(learner).Token, operation);

    [When("^the registrar attempts to (.+)$")]
    public Task WhenTheRegistrarAttempts(string operation) => AttemptAsync(AcceptanceContext.AdminToken, operation);

    /// <summary>Runs one registrar-only operation from the <c>Authorization.feature</c> examples.</summary>
    private Task<ApiResponse> AttemptAsync(string token, string operation)
    {
        if (operation == "create a course")
        {
            return context.SendAsync(HttpMethod.Post, "/api/courses", token, new { code = "NEW101", title = "New Course", prerequisiteCourseCodes = Array.Empty<string>() });
        }

        if (operation == "create an offering")
        {
            return context.SendAsync(HttpMethod.Post, "/api/offerings", token, new { courseCode = "CS101", term = "2027-Fall", capacity = 5 });
        }

        if (operation == "create a learner")
        {
            return context.SendAsync(HttpMethod.Post, "/api/learners", token, new { email = "new.learner@example.test", displayName = "New Learner", completedCourseCodes = Array.Empty<string>() });
        }

        if (operation == "look up a learner by email")
        {
            return context.SendAsync(HttpMethod.Get, "/api/learners?email=ava%40example.test", token);
        }

        if (SetCompletedCourses().Match(operation) is { Success: true } set)
        {
            return context.SendAsync(
                HttpMethod.Put,
                $"/api/learners/{context.Learner(set.Groups[1].Value).Id}/completed-courses",
                token,
                new { completedCourseCodes = new[] { "CS101" } });
        }

        if (ViewOfferingList().Match(operation) is { Success: true } view)
        {
            var path = view.Groups[1].Value == "registrations" ? "registrations" : "waitlist";
            return context.SendAsync(HttpMethod.Get, $"/api/offerings/{context.Offering(view.Groups[2].Value)}/{path}", token);
        }

        throw new InvalidOperationException($"Unknown registrar-only operation: '{operation}'.");
    }

    [GeneratedRegex(@"^set the completed courses of ""([^""]*)""$")]
    private static partial Regex SetCompletedCourses();

    [GeneratedRegex(@"^view the (registrations|waitlist) of ""([^""]*)""$")]
    private static partial Regex ViewOfferingList();
}
