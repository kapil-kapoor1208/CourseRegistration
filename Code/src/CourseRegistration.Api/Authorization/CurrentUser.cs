using System.Security.Claims;
using CourseRegistration.Api.Authentication;
using CourseRegistration.Core.Common;
using CourseRegistration.Service.Learners;

namespace CourseRegistration.Api.Authorization;

/// <summary>
/// The authenticated caller: email, roles, and the id of their learner record (DESIGN.md §8.1).
/// </summary>
/// <remarks>
/// Controllers and policies use this instead of parsing claims. It behaves the same under both
/// authentication schemes because both produce the same claim shape.
/// </remarks>
public interface ICurrentUser
{
    /// <summary>The caller's normalised email, or <see langword="null"/> when the token carries none.</summary>
    string? Email { get; }

    /// <summary><see langword="true"/> when the caller has the <c>Admin</c> role.</summary>
    bool IsAdmin { get; }

    /// <summary><see langword="true"/> when the caller has the <c>Learner</c> role.</summary>
    bool IsLearner { get; }

    /// <summary>
    /// Resolves the id of the learner record whose email matches the caller's (case-insensitive), or
    /// <see langword="null"/> when there is none (A11). The lookup runs at most once per request.
    /// </summary>
    Task<int?> GetLearnerIdAsync(CancellationToken cancellationToken = default);
}

/// <summary>Default <see cref="ICurrentUser"/>, scoped to one request.</summary>
public sealed class CurrentUser(IHttpContextAccessor httpContextAccessor, ILearnerService learners) : ICurrentUser
{
    private Task<int?>? _learnerId;

    private ClaimsPrincipal User => httpContextAccessor.HttpContext?.User ?? new ClaimsPrincipal();

    /// <inheritdoc />
    public string? Email
    {
        get
        {
            var raw = User.FindFirst(AuthConstants.EmailClaim)?.Value ?? User.FindFirst(AuthConstants.PreferredUsernameClaim)?.Value;
            return string.IsNullOrWhiteSpace(raw) ? null : EmailAddress.Canonicalize(raw);
        }
    }

    /// <inheritdoc />
    public bool IsAdmin => User.IsInRole(Roles.Admin);

    /// <inheritdoc />
    public bool IsLearner => User.IsInRole(Roles.Learner);

    /// <inheritdoc />
    public Task<int?> GetLearnerIdAsync(CancellationToken cancellationToken = default) =>
        _learnerId ??= ResolveLearnerIdAsync(cancellationToken);

    private async Task<int?> ResolveLearnerIdAsync(CancellationToken cancellationToken) =>
        Email is { } email ? await learners.FindIdByEmailAsync(email, cancellationToken).ConfigureAwait(false) : null;
}
