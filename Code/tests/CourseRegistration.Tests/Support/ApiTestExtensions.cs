using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;

namespace CourseRegistration.Tests.Support;

/// <summary>HTTP helpers for the API tests: JSON calls, problem assertions and standard data set up through the API.</summary>
public static class ApiTestExtensions
{
    /// <summary>POSTs a raw JSON string (for malformed-body tests).</summary>
    public static Task<HttpResponseMessage> PostRawAsync(this HttpClient client, string url, string json)
    {
        ArgumentNullException.ThrowIfNull(client);
        return client.PostAsync(new Uri(url, UriKind.Relative), new StringContent(json, Encoding.UTF8, "application/json"));
    }

    /// <summary>PUTs a value as JSON.</summary>
    public static Task<HttpResponseMessage> PutJsonAsync<T>(this HttpClient client, string url, T body)
    {
        ArgumentNullException.ThrowIfNull(client);
        return client.PutAsJsonAsync(new Uri(url, UriKind.Relative), body);
    }

    /// <summary>Reads the response body as a JSON node.</summary>
    public static async Task<JsonNode> JsonAsync(this HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);
        var text = await response.Content.ReadAsStringAsync();
        return JsonNode.Parse(text) ?? throw new InvalidOperationException("Empty JSON body.");
    }

    /// <summary>Asserts a status code, with the body in the failure message.</summary>
    public static async Task<JsonNode?> ExpectAsync(this HttpResponseMessage response, HttpStatusCode status)
    {
        ArgumentNullException.ThrowIfNull(response);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"Expected {(int)status} but got {(int)response.StatusCode}: {body}");
        return body.Length == 0 ? null : JsonNode.Parse(body);
    }

    /// <summary>Asserts an RFC 9457 problem with the given status and <c>code</c>, and returns it.</summary>
    public static async Task<JsonNode> ExpectProblemAsync(this HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var problem = await response.ExpectAsync(status) ?? throw new InvalidOperationException("Problem body expected.");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(code, (string?)problem["code"]);
        Assert.Equal((int)status, (int?)problem["status"]);
        Assert.StartsWith("https://errors.course-registration.local/", (string?)problem["type"], StringComparison.Ordinal);
        Assert.False(string.IsNullOrEmpty((string?)problem["title"]));
        return problem;
    }

    /// <summary>Creates a course as the registrar.</summary>
    public static async Task CreateCourseAsync(this HttpClient admin, string code, params string[] prerequisites) =>
        await (await admin.PostAsJsonAsync(new Uri("/api/courses", UriKind.Relative), new { code, title = $"{code} title", prerequisiteCourseCodes = prerequisites }))
            .ExpectAsync(HttpStatusCode.Created);

    /// <summary>Creates an offering as the registrar and returns its id.</summary>
    public static async Task<int> CreateOfferingAsync(this HttpClient admin, string courseCode, int capacity, string term = "2027-Spring")
    {
        var body = await (await admin.PostAsJsonAsync(new Uri("/api/offerings", UriKind.Relative), new { courseCode, term, capacity }))
            .ExpectAsync(HttpStatusCode.Created);
        return (int)body!["id"]!;
    }

    /// <summary>Creates a learner as the registrar and returns their id.</summary>
    public static async Task<int> CreateLearnerAsync(this HttpClient admin, string email, params string[] completed)
    {
        var body = await (await admin.PostAsJsonAsync(new Uri("/api/learners", UriKind.Relative), new { email, displayName = email.Split('@')[0], completedCourseCodes = completed }))
            .ExpectAsync(HttpStatusCode.Created);
        return (int)body!["id"]!;
    }

    /// <summary>Enrolls through the API with the given client.</summary>
    public static Task<HttpResponseMessage> EnrollAsync(this HttpClient client, int offeringId, int learnerId) =>
        client.PostAsJsonAsync(new Uri($"/api/offerings/{offeringId}/registrations", UriKind.Relative), new { learnerId });

    /// <summary>Drops through the API with the given client.</summary>
    public static Task<HttpResponseMessage> DropAsync(this HttpClient client, int offeringId, int learnerId) =>
        client.DeleteAsync(new Uri($"/api/offerings/{offeringId}/registrations/{learnerId}", UriKind.Relative));

    /// <summary>GETs a URL.</summary>
    public static Task<HttpResponseMessage> GetAsync(this HttpClient client, string url)
    {
        ArgumentNullException.ThrowIfNull(client);
        return client.GetAsync(new Uri(url, UriKind.Relative));
    }
}

/// <summary>
/// The standard data, created through the API as the registrar: CS101, CS201 (requires CS101), offering
/// CS201 with capacity 2, Ava and Ben (completed CS101; they have test tokens) and Cara (completed CS101)
/// and Zed (no completions), who have no tokens.
/// </summary>
public sealed record ApiScenario(int OfferingId, int Ava, int Ben, int Cara, int Zed)
{
    /// <summary>Creates the data in <paramref name="factory"/>.</summary>
    public static async Task<ApiScenario> CreateAsync(ApiFactory factory, int capacity = 2)
    {
        ArgumentNullException.ThrowIfNull(factory);
        using var admin = factory.CreateClient(ApiFactory.AdminToken);
        await admin.CreateCourseAsync("CS101");
        await admin.CreateCourseAsync("CS201", "CS101");
        var offeringId = await admin.CreateOfferingAsync("CS201", capacity);
        return new ApiScenario(
            offeringId,
            await admin.CreateLearnerAsync("ava@example.test", "CS101"),
            await admin.CreateLearnerAsync("ben@example.test", "CS101"),
            await admin.CreateLearnerAsync("cara@example.test", "CS101"),
            await admin.CreateLearnerAsync("zed@example.test"));
    }
}
