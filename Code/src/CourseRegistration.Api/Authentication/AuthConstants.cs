namespace CourseRegistration.Api.Authentication;

/// <summary>Names shared by the authentication schemes and the authorization policies.</summary>
public static class AuthConstants
{
    /// <summary>The Development and Testing scheme: static bearer tokens from configuration (DESIGN.md §8.2).</summary>
    public const string DevBearerScheme = "DevBearerToken";

    /// <summary>The claim holding the caller's email. Both schemes produce it (DESIGN.md §8.1).</summary>
    public const string EmailClaim = "email";

    /// <summary>Fallback email claim used by some OpenID Connect providers, such as Microsoft Entra ID.</summary>
    public const string PreferredUsernameClaim = "preferred_username";

    /// <summary>The claim holding the caller's roles. Both schemes produce it.</summary>
    public const string RoleClaim = "roles";

    /// <summary>Configuration section of the Development tokens.</summary>
    public const string DevTokensSection = "Authentication:DevTokens";

    /// <summary>Configuration section of the Production JWT settings.</summary>
    public const string JwtSection = "Authentication:Jwt";
}

/// <summary>Role names (D-013).</summary>
public static class Roles
{
    /// <summary>The registrar: manages the catalog and learners, and acts for any learner.</summary>
    public const string Admin = "Admin";

    /// <summary>A learner: acts only on their own learner record.</summary>
    public const string Learner = "Learner";
}
