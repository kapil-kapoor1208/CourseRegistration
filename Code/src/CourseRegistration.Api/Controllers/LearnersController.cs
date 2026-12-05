using System.ComponentModel.DataAnnotations;
using CourseRegistration.Api.Authorization;
using CourseRegistration.Api.Contracts;
using CourseRegistration.Api.Contracts.Validation;
using CourseRegistration.Api.ErrorHandling;
using CourseRegistration.Api.OpenApi;
using CourseRegistration.Core.Results;
using CourseRegistration.Service.Learners;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CourseRegistration.Api.Controllers;

/// <summary>Learners, identified by unique email, and their completed courses.</summary>
[Route("api/learners")]
[Tags("Learners")]
public sealed class LearnersController(
    ILearnerService learners,
    ICurrentUser currentUser,
    IAuthorizationService authorization) : ApiControllerBase
{
    /// <summary>Look up a learner by email</summary>
    /// <remarks>**Access:** Admin. Exact, case-insensitive match. Returns an empty array when there is no match.</remarks>
    /// <param name="email">The email to look up.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">Zero or one learner.</response>
    /// <response code="400">`VALIDATION_FAILED`: the email is missing or malformed.</response>
    /// <response code="403">`FORBIDDEN`: the caller lacks the Admin role.</response>
    [HttpGet]
    [Authorize(Policy = Policies.AdminOnly)]
    [Access(AccessAttribute.Admin)]
    [ProducesResponseType<IReadOnlyList<LearnerResponse>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemFactory.ProblemJson)]
    public async Task<ActionResult<IReadOnlyList<LearnerResponse>>> FindLearnersByEmail(
        [FromQuery, Required, LearnerEmail] string? email,
        CancellationToken cancellationToken)
    {
        var result = await learners.FindByEmailAsync(email, cancellationToken).ConfigureAwait(false);
        return result.IsSuccess ? Ok(result.Value.Select(l => l.ToResponse()).ToList()) : ErrorResult(result.Error);
    }

    /// <summary>Create a learner</summary>
    /// <remarks>**Access:** Admin. The email is trimmed, lower-cased, must be unique (case-insensitive), and cannot be changed later.</remarks>
    /// <param name="request">The learner to create.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="201">Learner created.</response>
    /// <response code="400">`VALIDATION_FAILED`.</response>
    /// <response code="403">`FORBIDDEN`: the caller lacks the Admin role.</response>
    /// <response code="409">`LEARNER_EMAIL_EXISTS`: a learner with this email already exists.</response>
    [HttpPost]
    [Authorize(Policy = Policies.AdminOnly)]
    [Access(AccessAttribute.Admin)]
    [Consumes("application/json")]
    [ProducesResponseType<LearnerResponse>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, ProblemFactory.ProblemJson)]
    public async Task<ActionResult<LearnerResponse>> CreateLearner([FromBody] CreateLearnerRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await learners.CreateAsync(
            new CreateLearnerCommand(request.Email, request.DisplayName, request.CompletedCourseCodes ?? []),
            cancellationToken).ConfigureAwait(false);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetLearner), new { learnerId = result.Value.Id }, result.Value.ToResponse())
            : ErrorResult(result.Error);
    }

    /// <summary>Get the caller's own learner record</summary>
    /// <remarks>
    /// **Access:** Any. The record is resolved from the token's email claim. Returns 404 `LEARNER_NOT_FOUND`
    /// when no learner record has that email, for example an Admin-only user or a learner not yet registered.
    /// </remarks>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The caller's learner record.</response>
    /// <response code="404">`LEARNER_NOT_FOUND`: no learner record has the caller's email.</response>
    [HttpGet("me")]
    [Access(AccessAttribute.Any)]
    [ProducesResponseType<LearnerResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemFactory.ProblemJson)]
    public async Task<ActionResult<LearnerResponse>> GetCurrentLearner(CancellationToken cancellationToken)
    {
        if (currentUser.Email is not { } email)
        {
            return ErrorResult(new Error(ErrorCode.LearnerNotFound, "The signed-in user's token carries no email."));
        }

        var result = await learners.GetByEmailAsync(email, cancellationToken).ConfigureAwait(false);
        return result.IsSuccess ? Ok(result.Value.ToResponse()) : ErrorResult(result.Error);
    }

    /// <summary>Get a learner</summary>
    /// <remarks>**Access:** SelfOrAdmin.</remarks>
    /// <param name="learnerId">The learner id (a positive integer).</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The learner.</response>
    /// <response code="400">`VALIDATION_FAILED`: the id is not a positive integer.</response>
    /// <response code="403">`FORBIDDEN`: a learner asked for another learner's record.</response>
    /// <response code="404">`LEARNER_NOT_FOUND`.</response>
    [HttpGet("{learnerId}")]
    [Access(AccessAttribute.SelfOrAdmin)]
    [ProducesResponseType<LearnerResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemFactory.ProblemJson)]
    public async Task<ActionResult<LearnerResponse>> GetLearner(
        [FromRoute, Range(1, int.MaxValue, ErrorMessage = "learnerId must be a positive integer.")] int learnerId,
        CancellationToken cancellationToken)
    {
        if (await AuthorizeSelfOrAdminAsync(authorization, learnerId).ConfigureAwait(false) is { } forbidden)
        {
            return forbidden;
        }

        var result = await learners.GetByIdAsync(learnerId, cancellationToken).ConfigureAwait(false);
        return result.IsSuccess ? Ok(result.Value.ToResponse()) : ErrorResult(result.Error);
    }

    /// <summary>Replace the learner's completed courses</summary>
    /// <remarks>
    /// **Access:** Admin. Learners cannot declare their own completions. Replaces the whole set. This can make a
    /// waitlisted learner ineligible; that is detected only when they reach the head of the waitlist, where they
    /// are skipped and removed. Existing enrollments are not affected.
    /// </remarks>
    /// <param name="learnerId">The learner id (a positive integer).</param>
    /// <param name="request">The new set of completed courses.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">Updated learner.</response>
    /// <response code="400">`VALIDATION_FAILED`.</response>
    /// <response code="403">`FORBIDDEN`: the caller lacks the Admin role.</response>
    /// <response code="404">`LEARNER_NOT_FOUND`.</response>
    [HttpPut("{learnerId}/completed-courses")]
    [Authorize(Policy = Policies.AdminOnly)]
    [Access(AccessAttribute.Admin)]
    [Consumes("application/json")]
    [ProducesResponseType<LearnerResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemFactory.ProblemJson)]
    public async Task<ActionResult<LearnerResponse>> ReplaceCompletedCourses(
        [FromRoute, Range(1, int.MaxValue, ErrorMessage = "learnerId must be a positive integer.")] int learnerId,
        [FromBody] UpdateCompletedCoursesRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await learners.ReplaceCompletedCoursesAsync(learnerId, request.CompletedCourseCodes, cancellationToken).ConfigureAwait(false);
        return result.IsSuccess ? Ok(result.Value.ToResponse()) : ErrorResult(result.Error);
    }
}
