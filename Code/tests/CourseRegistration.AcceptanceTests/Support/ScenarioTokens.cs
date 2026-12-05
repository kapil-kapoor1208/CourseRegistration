using System.Collections.Concurrent;
using CourseRegistration.Api.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CourseRegistration.AcceptanceTests.Support;

/// <summary>
/// Development tokens issued while a scenario runs, so every learner a scenario creates can sign in with
/// a token of their own through the real <see cref="DevBearerTokenHandler"/> (D-030).
/// </summary>
/// <remarks>
/// The handler reads its options through <see cref="IOptionsMonitor{TOptions}"/> on every request. A
/// post-configure step appends the issued tokens, and <see cref="Issue"/> evicts the cached options so
/// the next request sees the new token. Tokens are issued only in <c>Given</c> steps, never while
/// parallel requests are running.
/// </remarks>
public sealed class ScenarioTokens
{
    private readonly ConcurrentDictionary<string, DevTokenDefinition> _tokens = new(StringComparer.Ordinal);
    private int _sequence;

    /// <summary>Registers the post-configure step on the test host's services.</summary>
    public void Register(IServiceCollection services) =>
        services.PostConfigure<DevBearerTokenOptions>(AuthConstants.DevBearerScheme, options =>
        {
            foreach (var token in _tokens.Values)
            {
                options.Tokens.Add(token);
            }
        });

    /// <summary>Issues a fake token for <paramref name="email"/> with <paramref name="role"/>.</summary>
    /// <param name="host">The running host, whose cached options are evicted.</param>
    /// <param name="email">The email claim, as the identity provider would send it (not normalised).</param>
    /// <param name="role">The role claim.</param>
    /// <returns>The token value to send as <c>Authorization: Bearer</c>.</returns>
    public string Issue(IServiceProvider host, string email, string role)
    {
        ArgumentNullException.ThrowIfNull(host);
        var value = $"at-token-{Interlocked.Increment(ref _sequence)}";
        _tokens[value] = new DevTokenDefinition { Token = value, Email = email, Roles = [role] };
        host.GetRequiredService<IOptionsMonitorCache<DevBearerTokenOptions>>().TryRemove(AuthConstants.DevBearerScheme);
        return value;
    }
}
