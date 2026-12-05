using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;

namespace CourseRegistration.AcceptanceTests.Support;

/// <summary>
/// A fully read HTTP response. The body is read once, when the response arrives, so <c>Then</c> steps can
/// inspect it any number of times and the underlying message can be disposed straight away.
/// </summary>
/// <param name="Status">The status code.</param>
/// <param name="Body">The raw body; empty when there is none.</param>
/// <param name="ContentType">The media type of the body, if any.</param>
/// <param name="WwwAuthenticate">The <c>WWW-Authenticate</c> challenges sent with a 401.</param>
public sealed record ApiResponse(
    HttpStatusCode Status,
    string Body,
    string? ContentType,
    IReadOnlyList<AuthenticationHeaderValue> WwwAuthenticate)
{
    /// <summary>The body parsed as JSON.</summary>
    /// <exception cref="InvalidOperationException">The body is empty or not JSON.</exception>
    public JsonNode Json => JsonNode.Parse(Body) ?? throw new InvalidOperationException($"Expected a JSON body, got: '{Body}'.");

    /// <summary>The problem <c>code</c> extension, or null when the body is not a problem document.</summary>
    public string? ProblemCode =>
        ContentType == "application/problem+json" ? Json["code"]?.GetValue<string>() : null;

    /// <summary>Whether the status code is 2xx.</summary>
    public bool IsSuccess => (int)Status is >= 200 and < 300;

    /// <summary>Reads <paramref name="message"/> into an <see cref="ApiResponse"/>.</summary>
    public static async Task<ApiResponse> ReadAsync(HttpResponseMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var body = await message.Content.ReadAsStringAsync();
        return new ApiResponse(
            message.StatusCode,
            body,
            message.Content.Headers.ContentType?.MediaType,
            [.. message.Headers.WwwAuthenticate]);
    }

    /// <inheritdoc />
    public override string ToString() => $"{(int)Status} {ContentType}: {Body}";
}
