using CourseRegistration.Api.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace CourseRegistration.Api.Authorization;

/// <summary>The <see cref="Policies.SelfOrAdmin"/> requirement. The resource is the target learner id.</summary>
public sealed class SelfOrAdminRequirement : IAuthorizationRequirement;

/// <summary>
/// Succeeds for an <c>Admin</c>, or for a <c>Learner</c> whose own learner record (matched by token email)
/// has the target id (D-013).
/// </summary>
/// <remarks>
/// It never checks whether the target learner exists, so a learner cannot use 403 versus 404 to probe
/// for other learners' ids (DESIGN.md §5, D-022). A learner with no learner record always fails (A11).
/// </remarks>
public sealed class SelfOrAdminHandler(ICurrentUser currentUser) : AuthorizationHandler<SelfOrAdminRequirement, int>
{
    /// <inheritdoc />
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, SelfOrAdminRequirement requirement, int resource)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.User.IsInRole(Roles.Admin))
        {
            context.Succeed(requirement);
            return;
        }

        if (context.User.IsInRole(Roles.Learner)
            && await currentUser.GetLearnerIdAsync().ConfigureAwait(false) is { } ownId
            && ownId == resource)
        {
            context.Succeed(requirement);
        }
    }
}
