namespace CourseRegistration.Api.OpenApi;

/// <summary>
/// Documents an operation's access level in the OpenAPI document as the <c>x-access</c> extension
/// (<c>Any</c>, <c>Admin</c> or <c>SelfOrAdmin</c>), as in openapi.yaml.
/// </summary>
/// <remarks>Documentation only: enforcement is done by the authorization policies.</remarks>
/// <param name="level">The access level.</param>
[AttributeUsage(AttributeTargets.Method)]
public sealed class AccessAttribute(string level) : Attribute
{
    /// <summary>Any authenticated user.</summary>
    public const string Any = "Any";

    /// <summary>The <c>Admin</c> role.</summary>
    public const string Admin = "Admin";

    /// <summary>An <c>Admin</c>, or a <c>Learner</c> acting on their own learner id.</summary>
    public const string SelfOrAdmin = "SelfOrAdmin";

    /// <summary>The access level.</summary>
    public string Level { get; } = level;
}
