using Microsoft.AspNetCore.Authentication;

namespace CourseRegistration.Api.Authentication;

/// <summary>Options of the <see cref="DevBearerTokenHandler"/>: the configured static tokens.</summary>
public sealed class DevBearerTokenOptions : AuthenticationSchemeOptions
{
    /// <summary>The accepted tokens, bound from <c>Authentication:DevTokens</c>.</summary>
    public IList<DevTokenDefinition> Tokens { get; } = [];
}

/// <summary>
/// One Development token and the identity it stands for. Tokens are fake values for local use; they
/// are not secrets and are never accepted outside Development and Testing (DESIGN.md §8.2).
/// </summary>
public sealed class DevTokenDefinition
{
    /// <summary>The opaque token value sent as <c>Authorization: Bearer &lt;token&gt;</c>.</summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>The email of the identity, on the reserved <c>example.test</c> domain.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>The roles of the identity: <c>Admin</c> and/or <c>Learner</c>.</summary>
    public IList<string> Roles { get; set; } = [];
}
