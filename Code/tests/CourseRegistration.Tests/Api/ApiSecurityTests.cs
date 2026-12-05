using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CourseRegistration.Tests.Support;

namespace CourseRegistration.Tests.Api;

/// <summary>API-04, API-12, API-13 and the identity rules: authentication, authorization and check order.</summary>
public sealed class ApiSecurityTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();
    private ApiScenario _s = null!;

    public async Task InitializeAsync() => _s = await ApiScenario.CreateAsync(_factory);

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    [Theory]
    [InlineData(null)]
    [InlineData("Bearer")]
    [InlineData("Bearer ")]
    [InlineData("Bearer unknown-token")]
    [InlineData("Basic dXNlcjpwYXNz")]
    public async Task API_13_Missing_or_invalid_tokens_get_401_with_a_Bearer_challenge(string? authorization)
    {
        using var client = _factory.CreateClient(token: null);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/courses");
        if (authorization is not null)
        {
            request.Headers.TryAddWithoutValidation("Authorization", authorization);
        }

        var response = await client.SendAsync(request);

        await response.ExpectProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        Assert.StartsWith("Bearer", response.Headers.WwwAuthenticate.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task API_04_Check_order_and_existence_hiding()
    {
        using var ava = _factory.CreateClient(ApiFactory.AvaToken);
        using var admin = _factory.CreateClient(ApiFactory.AdminToken);
        using var anonymous = _factory.CreateClient(token: null);

        // (a) Learner, invalid body, Admin endpoint → 403 (role before validation).
        await (await ava.PostRawAsync("/api/offerings", "{\"capacity\": 0}")).ExpectProblemAsync(HttpStatusCode.Forbidden, "FORBIDDEN");
        // (b) Learner, invalid body, own enroll → 400 (validation before ownership).
        await (await ava.PostRawAsync($"/api/offerings/{_s.OfferingId}/registrations", "{\"learnerId\": 0}")).ExpectProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        // (c) Learner targets an unknown learner id → 403, not 404 (ownership before existence).
        await (await ava.EnrollAsync(_s.OfferingId, 99999)).ExpectProblemAsync(HttpStatusCode.Forbidden, "FORBIDDEN");
        await (await ava.GetAsync("/api/learners/99999")).ExpectProblemAsync(HttpStatusCode.Forbidden, "FORBIDDEN");
        // (d) Admin targets the same unknown id → 404.
        await (await admin.EnrollAsync(_s.OfferingId, 99999)).ExpectProblemAsync(HttpStatusCode.NotFound, "LEARNER_NOT_FOUND");
        // (e) Anonymous, invalid body → 401.
        await (await anonymous.PostRawAsync($"/api/offerings/{_s.OfferingId}/registrations", "{")).ExpectProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }

    [Fact]
    public async Task Learners_act_only_on_themselves_and_rejected_attempts_change_nothing()
    {
        using var ava = _factory.CreateClient(ApiFactory.AvaToken);
        using var ben = _factory.CreateClient(ApiFactory.BenToken);
        await (await ben.EnrollAsync(_s.OfferingId, _s.Ben)).ExpectAsync(HttpStatusCode.Created);
        var before = await SnapshotAsync();

        await (await ava.EnrollAsync(_s.OfferingId, _s.Cara)).ExpectProblemAsync(HttpStatusCode.Forbidden, "FORBIDDEN");
        await (await ava.DropAsync(_s.OfferingId, _s.Ben)).ExpectProblemAsync(HttpStatusCode.Forbidden, "FORBIDDEN");
        await (await ava.GetAsync($"/api/offerings/{_s.OfferingId}/registrations/{_s.Ben}")).ExpectProblemAsync(HttpStatusCode.Forbidden, "FORBIDDEN");
        await (await ava.GetAsync($"/api/learners/{_s.Ben}")).ExpectProblemAsync(HttpStatusCode.Forbidden, "FORBIDDEN");

        Assert.Equal(before, await SnapshotAsync());
        await (await ava.EnrollAsync(_s.OfferingId, _s.Ava)).ExpectAsync(HttpStatusCode.Created);
        await (await ava.GetAsync($"/api/offerings/{_s.OfferingId}/registrations/{_s.Ava}")).ExpectAsync(HttpStatusCode.OK);
        await (await ava.DropAsync(_s.OfferingId, _s.Ava)).ExpectAsync(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("POST", "/api/courses", "{\"code\":\"CS999\",\"title\":\"T\"}")]
    [InlineData("POST", "/api/offerings", "{\"courseCode\":\"CS101\",\"term\":\"T\",\"capacity\":1}")]
    [InlineData("POST", "/api/learners", "{\"email\":\"new@example.test\",\"displayName\":\"New\"}")]
    [InlineData("GET", "/api/learners?email=ava@example.test", null)]
    [InlineData("PUT", "/api/learners/1/completed-courses", "{\"completedCourseCodes\":[]}")]
    [InlineData("GET", "/api/offerings/1/registrations", null)]
    [InlineData("GET", "/api/offerings/1/waitlist", null)]
    public async Task Learners_cannot_call_registrar_only_operations(string method, string url, string? body)
    {
        using var ava = _factory.CreateClient(ApiFactory.AvaToken);
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (body is not null)
        {
            request.Content = new StringContent(body, MediaTypeHeaderValue.Parse("application/json"));
        }

        var problem = await (await ava.SendAsync(request)).ExpectProblemAsync(HttpStatusCode.Forbidden, "FORBIDDEN");
        Assert.Equal("This operation requires the Admin role.", (string?)problem["detail"]);
    }

    [Fact]
    public async Task A_signed_in_user_without_a_learner_record_cannot_enroll_and_has_no_me()
    {
        using var ghost = _factory.CreateClient(ApiFactory.GhostToken);

        await (await ghost.EnrollAsync(_s.OfferingId, _s.Ava)).ExpectProblemAsync(HttpStatusCode.Forbidden, "FORBIDDEN");
        await (await ghost.GetAsync("/api/learners/me")).ExpectProblemAsync(HttpStatusCode.NotFound, "LEARNER_NOT_FOUND");
        await (await ghost.GetAsync("/api/courses")).ExpectAsync(HttpStatusCode.OK); // the catalog is still readable
    }

    [Fact]
    public async Task A_token_email_in_a_different_case_matches_the_learner_record()
    {
        using var avaUpper = _factory.CreateClient(ApiFactory.AvaUpperCaseToken);

        Assert.Equal(_s.Ava, (int?)(await (await avaUpper.GetAsync("/api/learners/me")).ExpectAsync(HttpStatusCode.OK))!["id"]);
        await (await avaUpper.EnrollAsync(_s.OfferingId, _s.Ava)).ExpectAsync(HttpStatusCode.Created);
    }

    [Fact]
    public async Task API_12_Logs_contain_no_tokens_and_no_email_addresses()
    {
        using var ava = _factory.CreateClient(ApiFactory.AvaToken);
        using var admin = _factory.CreateClient(ApiFactory.AdminToken);
        using var bad = _factory.CreateClient("test-wrong-token");
        await (await ava.EnrollAsync(_s.OfferingId, _s.Ava)).ExpectAsync(HttpStatusCode.Created);
        await (await admin.GetAsync("/api/learners?email=ava@example.test")).ExpectAsync(HttpStatusCode.OK);
        await (await ava.DropAsync(_s.OfferingId, _s.Ava)).ExpectAsync(HttpStatusCode.OK);
        await (await bad.GetAsync("/api/courses")).ExpectAsync(HttpStatusCode.Unauthorized);

        var logs = _factory.Logs.ToArray();
        Assert.NotEmpty(logs);
        Assert.DoesNotContain(logs, l => l.Contains("test-", StringComparison.Ordinal) && l.Contains("-token", StringComparison.Ordinal));
        Assert.DoesNotContain(logs, l => l.Contains("@example.test", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task API_13_Production_does_not_register_the_development_scheme()
    {
        await using var production = ProductionHost.Create();
        using var client = production.CreateClient("test-admin-token");

        var response = await client.GetAsync("/api/courses");

        await response.ExpectProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        Assert.Contains("invalid_token", response.Headers.WwwAuthenticate.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task API_13_Production_refuses_to_start_when_development_tokens_are_configured()
    {
        await using var production = ProductionHost.Create(new Dictionary<string, string?>
        {
            ["Authentication:DevTokens:0:Token"] = "dev-admin-token",
            ["Authentication:DevTokens:0:Email"] = "registrar@example.test",
            ["Authentication:DevTokens:0:Roles:0"] = "Admin",
        });

        var error = Assert.Throws<InvalidOperationException>(() => production.CreateClient(token: null));
        Assert.Contains("Refusing to start", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Production_JWT_claims_map_to_the_same_principal_as_in_Development()
    {
        await using var production = ProductionHost.Create();
        using var admin = production.CreateClient(ProductionHost.CreateToken("registrar@example.test", ["Admin"]));
        await admin.CreateCourseAsync("CS101");
        var avaId = await admin.CreateLearnerAsync("ava@example.test");

        // email claim (any case) → learner record; roles claim → Learner role.
        using var ava = production.CreateClient(ProductionHost.CreateToken("AVA@example.test", ["Learner"]));
        Assert.Equal(avaId, (int?)(await (await ava.GetAsync("/api/learners/me")).ExpectAsync(HttpStatusCode.OK))!["id"]);
        await (await ava.PostAsJsonAsync("/api/courses", new { code = "CS102", title = "T" })).ExpectProblemAsync(HttpStatusCode.Forbidden, "FORBIDDEN");

        // preferred_username is the fallback when the email claim is absent (Entra ID).
        using var viaUsername = production.CreateClient(ProductionHost.CreateToken(null, ["Learner"], preferredUsername: "ava@example.test"));
        await (await viaUsername.GetAsync("/api/learners/me")).ExpectAsync(HttpStatusCode.OK);

        // Wrong audience → 401.
        using var wrongAudience = production.CreateClient(ProductionHost.CreateToken("ava@example.test", ["Learner"], audience: "api://someone-else"));
        await (await wrongAudience.GetAsync("/api/courses")).ExpectProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }

    private async Task<string> SnapshotAsync()
    {
        using var admin = _factory.CreateClient(ApiFactory.AdminToken);
        return (await (await admin.GetAsync($"/api/offerings/{_s.OfferingId}/registrations")).ExpectAsync(HttpStatusCode.OK))!.ToJsonString();
    }
}
