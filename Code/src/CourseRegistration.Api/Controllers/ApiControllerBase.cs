using CourseRegistration.Api.Authorization;
using CourseRegistration.Api.ErrorHandling;
using CourseRegistration.Core.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CourseRegistration.Api.Controllers;

/// <summary>
/// Base class of the API controllers: maps Service results to HTTP, and runs the Self-or-Admin check.
/// </summary>
/// <remarks>
/// Every endpoint can return <c>401</c>, so that response is declared once here. Controllers call only
/// <c>I…Service</c> interfaces, never repositories or the DbContext (DESIGN.md §3.2.1).
/// </remarks>
[ApiController]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, ProblemFactory.ProblemJson)]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>Returns the problem response for a Service-layer error.</summary>
    protected ObjectResult ErrorResult(Error error) => ProblemFactory.ToActionResult(ProblemFactory.FromError(error, HttpContext));

    /// <summary>Returns a <c>403 FORBIDDEN</c> problem response.</summary>
    protected ObjectResult ForbiddenResult(string detail) =>
        ProblemFactory.ToActionResult(ProblemFactory.Create(ErrorCode.Forbidden, detail, HttpContext));

    /// <summary>
    /// Applies the <see cref="Policies.SelfOrAdmin"/> policy to <paramref name="learnerId"/>. It runs after
    /// request validation and before any existence check, so an unknown id gives <c>403</c>, not <c>404</c>,
    /// to a learner (D-022).
    /// </summary>
    /// <returns><see langword="null"/> when allowed; otherwise the <c>403</c> response to return.</returns>
    protected async Task<ObjectResult?> AuthorizeSelfOrAdminAsync(IAuthorizationService authorization, int learnerId)
    {
        ArgumentNullException.ThrowIfNull(authorization);
        var result = await authorization.AuthorizeAsync(User, learnerId, Policies.SelfOrAdmin).ConfigureAwait(false);
        return result.Succeeded ? null : ForbiddenResult("Learners may act only on their own learner record and registrations.");
    }
}
