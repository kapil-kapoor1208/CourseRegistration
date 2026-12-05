using CourseRegistration.Api.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace CourseRegistration.Api.Authorization;

/// <summary>Authorization policy names and registration (DESIGN.md §8.4).</summary>
public static class Policies
{
    /// <summary>Role <c>Admin</c> only: catalog writes, learner management, roster and waitlist.</summary>
    public const string AdminOnly = "AdminOnly";

    /// <summary>
    /// Role <c>Admin</c>, or role <c>Learner</c> acting on their own learner id. Resource-based: evaluated
    /// in the action with the target learner id, after request validation (check order, D-022).
    /// </summary>
    public const string SelfOrAdmin = "SelfOrAdmin";

    /// <summary>
    /// Adds the policies. The fallback policy requires an authenticated user on every endpoint that
    /// does not ask for something stricter.
    /// </summary>
    public static IServiceCollection AddCourseRegistrationAuthorization(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(AdminOnly, policy => policy.RequireAuthenticatedUser().RequireRole(Roles.Admin))
            .AddPolicy(SelfOrAdmin, policy => policy.RequireAuthenticatedUser().AddRequirements(new SelfOrAdminRequirement()));

        services.AddScoped<IAuthorizationHandler, SelfOrAdminHandler>();
        services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationMiddlewareResultHandler, ProblemDetailsAuthorizationResultHandler>();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        return services;
    }
}
