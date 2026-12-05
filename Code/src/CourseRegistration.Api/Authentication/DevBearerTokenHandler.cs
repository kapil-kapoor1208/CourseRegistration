using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using CourseRegistration.Core.Common;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace CourseRegistration.Api.Authentication;

/// <summary>
/// Authenticates <c>Authorization: Bearer &lt;token&gt;</c> against the static tokens in configuration
/// (Development and Testing only, DESIGN.md §8.2).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>No header, or a non-Bearer header: no result, so the request is challenged with <c>401</c>.</item>
/// <item>An empty or unknown token: a failure, challenged with <c>401</c> and <c>error="invalid_token"</c>.</item>
/// <item>Tokens are compared in constant time (on SHA-256 digests, so lengths do not leak) and never logged.</item>
/// </list>
/// The principal carries the same <c>email</c> and <c>roles</c> claims as the Production JWT scheme.
/// </remarks>
public sealed class DevBearerTokenHandler(
    IOptionsMonitor<DevBearerTokenOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<DevBearerTokenOptions>(options, logger, encoder)
{
    private const string BearerPrefix = "Bearer ";

    /// <inheritdoc />
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string? header = Request.Headers.Authorization;
        if (string.IsNullOrEmpty(header) || !header.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var token = header[BearerPrefix.Length..].Trim();
        if (token.Length == 0)
        {
            return Task.FromResult(AuthenticateResult.Fail("The bearer token is empty."));
        }

        var definition = FindToken(token);
        if (definition is null)
        {
            return Task.FromResult(AuthenticateResult.Fail("The bearer token is not recognised."));
        }

        var claims = new List<Claim> { new(AuthConstants.EmailClaim, EmailAddress.Canonicalize(definition.Email)) };
        claims.AddRange(definition.Roles.Select(role => new Claim(AuthConstants.RoleClaim, role)));

        var identity = new ClaimsIdentity(claims, Scheme.Name, AuthConstants.EmailClaim, AuthConstants.RoleClaim);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }

    /// <inheritdoc />
    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var result = await HandleAuthenticateOnceSafeAsync().ConfigureAwait(false);
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.Append(
            HeaderNames.WWWAuthenticate,
            result.Failure is null ? "Bearer" : "Bearer error=\"invalid_token\"");
    }

    /// <summary>
    /// Looks the token up without short-circuiting, so the time taken does not reveal how many
    /// characters matched or which entry matched.
    /// </summary>
    private DevTokenDefinition? FindToken(string token)
    {
        var presented = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        DevTokenDefinition? match = null;
        foreach (var candidate in Options.Tokens)
        {
            var expected = SHA256.HashData(Encoding.UTF8.GetBytes(candidate.Token));
            if (CryptographicOperations.FixedTimeEquals(presented, expected) && !string.IsNullOrEmpty(candidate.Token))
            {
                match = candidate;
            }
        }

        return match;
    }
}
