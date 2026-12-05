using System.Net;
using System.Net.Http.Json;
using CourseRegistration.Core.Results;
using CourseRegistration.Service.Catalog;
using CourseRegistration.Service.Registrations;
using CourseRegistration.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace CourseRegistration.Tests.Api;

/// <summary>API-02, API-03, API-05, API-09: the error model and request validation (AC5).</summary>
public sealed class ApiErrorTests : IAsyncLifetime
{
    private readonly ApiFactory _factory = new();
    private HttpClient _admin = null!;
    private ApiScenario _s = null!;

    public async Task InitializeAsync()
    {
        _admin = _factory.CreateClient(ApiFactory.AdminToken);
        _s = await ApiScenario.CreateAsync(_factory);
    }

    public async Task DisposeAsync()
    {
        _admin.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task API_02_Registration_errors_carry_their_code_and_extensions()
    {
        await (await _admin.EnrollAsync(_s.OfferingId, _s.Ava)).ExpectAsync(HttpStatusCode.Created);
        await (await _admin.EnrollAsync(_s.OfferingId, _s.Ben)).ExpectAsync(HttpStatusCode.Created);
        await (await _admin.EnrollAsync(_s.OfferingId, _s.Cara)).ExpectAsync(HttpStatusCode.Created);

        var enrolled = await (await _admin.EnrollAsync(_s.OfferingId, _s.Ava)).ExpectProblemAsync(HttpStatusCode.Conflict, "ALREADY_ENROLLED");
        Assert.Equal("Enrolled", (string?)enrolled["currentRegistration"]!["status"]);

        var waitlisted = await (await _admin.EnrollAsync(_s.OfferingId, _s.Cara)).ExpectProblemAsync(HttpStatusCode.Conflict, "ALREADY_WAITLISTED");
        Assert.Equal(1, (int?)waitlisted["currentRegistration"]!["waitlistPosition"]);

        var missing = await (await _admin.EnrollAsync(_s.OfferingId, _s.Zed)).ExpectProblemAsync(HttpStatusCode.UnprocessableEntity, "PREREQUISITES_NOT_MET");
        Assert.Equal(["CS101"], missing["missingPrerequisites"]!.AsArray().Select(n => (string?)n));

        await (await _admin.DropAsync(_s.OfferingId, _s.Zed)).ExpectProblemAsync(HttpStatusCode.NotFound, "NOT_REGISTERED");
        await (await _admin.EnrollAsync(99999, _s.Ava)).ExpectProblemAsync(HttpStatusCode.NotFound, "OFFERING_NOT_FOUND");
        await (await _admin.EnrollAsync(_s.OfferingId, 99999)).ExpectProblemAsync(HttpStatusCode.NotFound, "LEARNER_NOT_FOUND");
        await (await _admin.GetAsync($"/api/offerings/{_s.OfferingId}/registrations/{_s.Zed}")).ExpectProblemAsync(HttpStatusCode.NotFound, "NOT_REGISTERED");
        await (await _admin.GetAsync("/api/learners/99999")).ExpectProblemAsync(HttpStatusCode.NotFound, "LEARNER_NOT_FOUND");
        await (await _admin.GetAsync("/api/offerings/99999/waitlist")).ExpectProblemAsync(HttpStatusCode.NotFound, "OFFERING_NOT_FOUND");
    }

    [Fact]
    public async Task API_02_Concurrency_conflict_maps_to_409()
    {
        await using var factory = new ApiFactory(configureServices: services =>
            services.AddScoped<IRegistrationService>(_ => new ConflictingRegistrationService()));
        using var admin = factory.CreateClient(ApiFactory.AdminToken);

        await (await admin.DropAsync(1, 1)).ExpectProblemAsync(HttpStatusCode.Conflict, "CONCURRENCY_CONFLICT");
    }

    [Fact]
    public async Task API_05_Catalog_and_learner_errors()
    {
        await (await _admin.PostAsJsonAsync("/api/courses", new { code = "cs201", title = "Again" })).ExpectProblemAsync(HttpStatusCode.Conflict, "COURSE_CODE_EXISTS");
        await (await _admin.PostAsJsonAsync("/api/courses", new { code = "CS301", title = "Algorithms", prerequisiteCourseCodes = new[] { "CS999" } })).ExpectProblemAsync(HttpStatusCode.UnprocessableEntity, "UNKNOWN_PREREQUISITE");
        await (await _admin.PostAsJsonAsync("/api/offerings", new { courseCode = "CS999", term = "2027-Spring", capacity = 5 })).ExpectProblemAsync(HttpStatusCode.NotFound, "COURSE_NOT_FOUND");
        await (await _admin.GetAsync("/api/courses/CS999")).ExpectProblemAsync(HttpStatusCode.NotFound, "COURSE_NOT_FOUND");
        await (await _admin.GetAsync("/api/courses/x")).ExpectProblemAsync(HttpStatusCode.NotFound, "COURSE_NOT_FOUND");
        await (await _admin.PostAsJsonAsync("/api/learners", new { email = "AVA@example.test", displayName = "Ava" })).ExpectProblemAsync(HttpStatusCode.Conflict, "LEARNER_EMAIL_EXISTS");
        await (await _admin.PutJsonAsync("/api/learners/99999/completed-courses", new { completedCourseCodes = Array.Empty<string>() })).ExpectProblemAsync(HttpStatusCode.NotFound, "LEARNER_NOT_FOUND");
    }

    [Theory]
    [InlineData("{\"learnerId\": 0}", "learnerId")]
    [InlineData("{\"learnerId\": -5}", "learnerId")]
    [InlineData("{\"learnerId\": \"abc\"}", "learnerId")]
    [InlineData("{}", "learnerId")]
    [InlineData("{\"learnerId\": 1, \"extra\": true}", "extra")]
    [InlineData("{\"learnerId\": ", null)]
    [InlineData("", null)]
    public async Task API_03_Malformed_enroll_bodies_are_rejected_and_change_nothing(string body, string? field)
    {
        var before = await SeatsAsync();

        var problem = await (await _admin.PostRawAsync($"/api/offerings/{_s.OfferingId}/registrations", body))
            .ExpectProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");

        var errors = problem["errors"]!.AsObject();
        Assert.NotEmpty(errors);
        if (field is not null)
        {
            Assert.True(errors.ContainsKey(field), $"Expected an error for '{field}' in {errors.ToJsonString()}");
        }

        Assert.Equal(before, await SeatsAsync());
    }

    [Theory]
    [InlineData("GET", "/api/offerings/abc")]
    [InlineData("GET", "/api/offerings/0")]
    [InlineData("GET", "/api/offerings/-1/waitlist")]
    [InlineData("DELETE", "/api/offerings/1/registrations/abc")]
    [InlineData("GET", "/api/offerings/1/registrations/0")]
    [InlineData("GET", "/api/learners/abc")]
    [InlineData("GET", "/api/offerings/99999999999/registrations")]
    public async Task API_03_Malformed_route_ids_are_400_not_404(string method, string url)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), url);

        await (await _admin.SendAsync(request)).ExpectProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1001)]
    public async Task API_03_Capacity_outside_1_to_1000_is_rejected(int capacity)
    {
        var problem = await (await _admin.PostAsJsonAsync("/api/offerings", new { courseCode = "CS201", term = "2027-Spring", capacity }))
            .ExpectProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");

        Assert.True(problem["errors"]!.AsObject().ContainsKey("capacity"));
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("ava@")]
    [InlineData("")]
    public async Task API_03_Invalid_learner_email_is_rejected(string email)
    {
        var problem = await (await _admin.PostAsJsonAsync("/api/learners", new { email, displayName = "Someone" }))
            .ExpectProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");

        Assert.True(problem["errors"]!.AsObject().ContainsKey("email"));
        await (await _admin.GetAsync($"/api/learners?email={Uri.EscapeDataString(email)}")).ExpectProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task API_03_Duplicate_or_malformed_course_code_lists_are_rejected()
    {
        await (await _admin.PostAsJsonAsync("/api/courses", new { code = "CS401", title = "T", prerequisiteCourseCodes = new[] { "CS101", "cs101" } }))
            .ExpectProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await (await _admin.PutJsonAsync($"/api/learners/{_s.Ava}/completed-courses", new { completedCourseCodes = new[] { "C" } }))
            .ExpectProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await (await _admin.PutJsonAsync($"/api/learners/{_s.Ava}/completed-courses", new { }))
            .ExpectProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task API_09_Unhandled_exceptions_return_a_generic_500_without_details()
    {
        await using var factory = new ApiFactory(configureServices: services =>
            services.AddScoped<ICatalogService>(_ => throw new InvalidOperationException("Sensitive internal detail")));
        using var admin = factory.CreateClient(ApiFactory.AdminToken);

        var response = await admin.GetAsync("/api/courses");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("Sensitive internal detail", body, StringComparison.Ordinal);
        Assert.DoesNotContain("   at ", body, StringComparison.Ordinal);
    }

    private async Task<string> SeatsAsync() =>
        (await (await _admin.GetAsync($"/api/offerings/{_s.OfferingId}")).ExpectAsync(HttpStatusCode.OK))!["seats"]!.ToJsonString();

    /// <summary>A registration service whose writes always lose the concurrency race.</summary>
    private sealed class ConflictingRegistrationService : IRegistrationService
    {
        private static readonly Error Conflict = new(ErrorCode.ConcurrencyConflict, "Simulated conflict.");

        public Task<Result<RegistrationView>> EnrollAsync(int offeringId, int learnerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<RegistrationView>.Failure(Conflict));

        public Task<Result<DropResult>> DropAsync(int offeringId, int learnerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<DropResult>.Failure(Conflict));

        public Task<Result<RegistrationView>> GetActiveAsync(int offeringId, int learnerId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<IReadOnlyList<RegistrationView>>> ListAsync(int offeringId, CourseRegistration.Core.Enums.RegistrationStatus? status, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<WaitlistView>> GetWaitlistAsync(int offeringId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
