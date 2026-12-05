using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using CourseRegistration.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace CourseRegistration.AcceptanceTests.Support;

/// <summary>A learner known to the scenario by name.</summary>
/// <param name="Name">The name used in the feature file, for example <c>Ava</c>.</param>
/// <param name="Id">The learner id the API assigned.</param>
/// <param name="Email">The email the learner was created with.</param>
/// <param name="Token">The learner's own Development token.</param>
public sealed record ScenarioLearner(string Name, int Id, string Email, string Token);

/// <summary>
/// The state of one scenario (DESIGN.md §10.1, D-030). Reqnroll creates one per scenario and injects it
/// into every step class, so steps share the host, the name-to-id maps and the last response.
/// </summary>
/// <remarks>
/// Every scenario gets its own in-memory host and InMemory database. Feature files refer to learners and
/// offerings by name ("Ava", "CS201-A"); this context maps those names to the ids the API assigned, so
/// no feature file contains an id the API did not return, except deliberately unknown ids such as 99999.
/// </remarks>
public sealed class AcceptanceContext : IAsyncDisposable
{
    private readonly Dictionary<string, ScenarioLearner> _learners = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _offerings = new(StringComparer.Ordinal);
    private ApiFactory? _host;
    private HttpClient? _client;
    private ApiResponse? _lastResponse;
    private bool _disposed;

    /// <summary>The tokens issued in this scenario.</summary>
    public ScenarioTokens Tokens { get; } = new();

    /// <summary>The scenario's host: the API in the <c>Testing</c> environment.</summary>
    public ApiFactory Host => _host ?? throw new InvalidOperationException("The scenario host has not been started.");

    /// <summary>The registrar's (Admin) token.</summary>
    public static string AdminToken => ApiFactory.AdminToken;

    /// <summary>Learners created by "N eligible learners exist", in creation order.</summary>
    public List<ScenarioLearner> NumberedLearners { get; } = [];

    /// <summary>The token of "that user" from the signed-in-user steps.</summary>
    public string? SignedInUserToken { get; set; }

    /// <summary>The responses of the last set of parallel requests.</summary>
    public IReadOnlyList<ApiResponse> ParallelResponses { get; set; } = [];

    /// <summary>The offering state recorded by "I record the state of ...".</summary>
    public string? RecordedState { get; set; }

    /// <summary>A Production-mode host started by a <c>@production</c> scenario, if any.</summary>
    public ApiFactory? ProductionApi { get; set; }

    /// <summary>The exception thrown when a host was expected to fail at startup.</summary>
    public Exception? StartupError { get; set; }

    /// <summary>The response of the last request.</summary>
    public ApiResponse LastResponse
    {
        get => _lastResponse ?? throw new InvalidOperationException("No request has been sent in this scenario.");
        set => _lastResponse = value;
    }

    /// <summary>Starts the scenario's host with its own InMemory database.</summary>
    public void Start()
    {
        _host = new ApiFactory(configureServices: Tokens.Register);
        _client = _host.CreateClient(token: null);
    }

    /// <summary>Adds a learner to the name map and issues their token.</summary>
    public ScenarioLearner AddLearner(string name, int id, string email)
    {
        var learner = new ScenarioLearner(name, id, email, Tokens.Issue(Host.Services, email, "Learner"));
        _learners[name] = learner;
        return learner;
    }

    /// <summary>The learner called <paramref name="name"/>.</summary>
    public ScenarioLearner Learner(string name) =>
        _learners.TryGetValue(name, out var learner) ? learner : throw new InvalidOperationException($"No learner called '{name}' exists in this scenario.");

    /// <summary>The name of the learner with <paramref name="id"/>, or <c>#id</c> when the scenario did not name them.</summary>
    public string NameOf(int id) =>
        _learners.Values.FirstOrDefault(l => l.Id == id)?.Name
        ?? NumberedLearners.FirstOrDefault(l => l.Id == id)?.Name
        ?? $"#{id}";

    /// <summary>Records the id of the offering called <paramref name="name"/>.</summary>
    public void AddOffering(string name, int id) => _offerings[name] = id;

    /// <summary>The id of the offering called <paramref name="name"/>.</summary>
    public int Offering(string name) =>
        _offerings.TryGetValue(name, out var id) ? id : throw new InvalidOperationException($"No offering called '{name}' exists in this scenario.");

    /// <summary>Sends a request as the holder of <paramref name="token"/> and records the response.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="url">The relative URL.</param>
    /// <param name="token">The bearer token; none when null.</param>
    /// <param name="body">An object to send as JSON; none when null.</param>
    public async Task<ApiResponse> SendAsync(HttpMethod method, string url, string? token, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await SendAndRecordAsync(request);
    }

    /// <summary>
    /// Sends a request exactly as given: the <c>Authorization</c> header value and the body are not
    /// validated or encoded, so malformed headers and bodies reach the API unchanged.
    /// </summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="url">The relative URL.</param>
    /// <param name="authorization">The raw <c>Authorization</c> value; no header when empty.</param>
    /// <param name="rawJson">The raw body, sent as <c>application/json</c>; none when null.</param>
    public async Task<ApiResponse> SendRawAsync(HttpMethod method, string url, string authorization, string? rawJson = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (authorization.Length > 0)
        {
            request.Headers.TryAddWithoutValidation("Authorization", authorization);
        }

        if (rawJson is not null)
        {
            request.Content = new StringContent(rawJson, Encoding.UTF8, "application/json");
        }

        return await SendAndRecordAsync(request);
    }

    /// <summary>Sends an enrollment request for <paramref name="learnerId"/>.</summary>
    public Task<ApiResponse> EnrollAsync(int offeringId, int learnerId, string token) =>
        SendAsync(HttpMethod.Post, $"/api/offerings/{offeringId}/registrations", token, new { learnerId });

    /// <summary>Sends a drop request for <paramref name="learnerId"/>.</summary>
    public Task<ApiResponse> DropAsync(int offeringId, int learnerId, string token) =>
        SendAsync(HttpMethod.Delete, $"/api/offerings/{offeringId}/registrations/{learnerId}", token);

    /// <summary>
    /// Reads <paramref name="url"/> as the registrar for an assertion. Unlike <see cref="SendAsync"/>, it
    /// does not replace <see cref="LastResponse"/>, so a <c>Then</c> step never hides the response under test.
    /// </summary>
    public async Task<JsonNode> ReadAsAdminAsync(string url)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AdminToken);
        using var message = await Client.SendAsync(request);
        var response = await ApiResponse.ReadAsync(message);
        Assert.True(response.Status == HttpStatusCode.OK, $"GET {url} failed: {response}");
        return response.Json;
    }

    /// <summary>The offering's registrations (the roster), optionally filtered by status.</summary>
    public async Task<JsonArray> RosterAsync(int offeringId, string? status = null) =>
        (await ReadAsAdminAsync($"/api/offerings/{offeringId}/registrations" + (status is null ? string.Empty : $"?status={status}"))).AsArray();

    /// <summary>
    /// A text snapshot of everything stored about an offering: its capacity, queue counter and version,
    /// and every registration row. Equal snapshots mean that nothing about the offering was written.
    /// </summary>
    public Task<string> SnapshotAsync(int offeringId) =>
        Host.Db(async db =>
        {
            var offering = await db.Offerings.AsNoTracking().SingleAsync(o => o.Id == offeringId);
            var rows = await db.Registrations.AsNoTracking()
                .Where(r => r.OfferingId == offeringId)
                .OrderBy(r => r.Id)
                .Select(r => $"{r.Id}:{r.LearnerId}:{r.Status}:{r.QueueNumber}:{r.StatusChangedAt:O}")
                .ToListAsync();
            return $"capacity={offering.Capacity};next={offering.NextQueueNumber};version={offering.Version};rows=[{string.Join(", ", rows)}]";
        });

    /// <summary>Releases the scenario's hosts.</summary>
    /// <remarks>Idempotent: the AfterScenario hook calls it, and the Reqnroll container may as well.</remarks>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _client?.Dispose();
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }

        if (ProductionApi is not null)
        {
            await ProductionApi.DisposeAsync();
        }
    }

    /// <summary>Splits a comma-separated list such as <c>"CS101, MA101"</c>; an empty string gives an empty list.</summary>
    public static string[] SplitList(string? value) =>
        string.IsNullOrWhiteSpace(value) ? [] : value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private HttpClient Client => _client ?? throw new InvalidOperationException("The scenario host has not been started.");

    private async Task<ApiResponse> SendAndRecordAsync(HttpRequestMessage request)
    {
        using var message = await Client.SendAsync(request);
        var response = await ApiResponse.ReadAsync(message);
        _lastResponse = response;
        return response;
    }
}
