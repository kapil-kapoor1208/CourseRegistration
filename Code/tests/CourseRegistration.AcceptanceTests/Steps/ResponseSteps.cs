using CourseRegistration.AcceptanceTests.Support;

namespace CourseRegistration.AcceptanceTests.Steps;

/// <summary>Assertions on the status and error body of the last response.</summary>
[Binding]
public sealed class ResponseSteps(AcceptanceContext context)
{
    [Then("the response status is {int}")]
    public void ThenTheResponseStatusIs(int status) =>
        Assert.True((int)context.LastResponse.Status == status, $"Expected {status}, got: {context.LastResponse}");

    [Then("the request succeeds")]
    public void ThenTheRequestSucceeds() =>
        Assert.True(context.LastResponse.IsSuccess, $"Expected a 2xx response, got: {context.LastResponse}");

    /// <summary>
    /// Checks the status, the <c>application/problem+json</c> media type and the machine-readable <c>code</c>
    /// (D-021), so a rejection is only accepted for the documented reason.
    /// </summary>
    [Then("the request is rejected with status {int} and code {string}")]
    public void ThenTheRequestIsRejected(int status, string code)
    {
        var response = context.LastResponse;
        Assert.True((int)response.Status == status, $"Expected {status} {code}, got: {response}");
        Assert.Equal("application/problem+json", response.ContentType);
        Assert.Equal(code, response.ProblemCode);
    }

    [Then("the response includes a {string} authentication challenge")]
    public void ThenTheResponseIncludesAChallenge(string scheme) =>
        Assert.Contains(context.LastResponse.WwwAuthenticate, challenge => challenge.Scheme == scheme);
}
