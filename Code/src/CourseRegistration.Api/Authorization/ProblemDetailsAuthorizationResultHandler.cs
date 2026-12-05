using CourseRegistration.Api.ErrorHandling;
using CourseRegistration.Core.Results;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Authorization.Policy;

namespace CourseRegistration.Api.Authorization;

/// <summary>
/// Writes the <c>401 UNAUTHENTICATED</c> and <c>403 FORBIDDEN</c> responses of the authorization
/// middleware as problem details, so they share the error model of every other response.
/// </summary>
/// <remarks>
/// For a challenge, the authentication scheme runs first, so it sets the status and the
/// <c>WWW-Authenticate</c> header; this handler only adds the body.
/// </remarks>
public sealed class ProblemDetailsAuthorizationResultHandler(IProblemDetailsService problemDetailsService) : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    /// <inheritdoc />
    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(authorizeResult);

        if (authorizeResult.Challenged)
        {
            foreach (var scheme in policy.AuthenticationSchemes.DefaultIfEmpty(null))
            {
                await (scheme is null ? context.ChallengeAsync() : context.ChallengeAsync(scheme)).ConfigureAwait(false);
            }

            await WriteAsync(context, ErrorCode.Unauthenticated, "A valid bearer token is required.").ConfigureAwait(false);
            return;
        }

        if (authorizeResult.Forbidden)
        {
            var requiresRole = authorizeResult.AuthorizationFailure?.FailedRequirements.OfType<RolesAuthorizationRequirement>().Any() == true;
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await WriteAsync(
                context,
                ErrorCode.Forbidden,
                requiresRole ? "This operation requires the Admin role." : "You are not allowed to perform this operation.").ConfigureAwait(false);
            return;
        }

        await _default.HandleAsync(next, context, policy, authorizeResult).ConfigureAwait(false);
    }

    /// <summary>Writes the problem body; skipped when the client's Accept header rules out JSON.</summary>
    private async Task WriteAsync(HttpContext context, ErrorCode code, string detail) =>
        await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = ProblemFactory.Create(code, detail, context),
        }).ConfigureAwait(false);
}
