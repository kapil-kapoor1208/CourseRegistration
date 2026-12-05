using System.ComponentModel.DataAnnotations;
using CourseRegistration.Api.Authorization;
using CourseRegistration.Api.Contracts;
using CourseRegistration.Api.ErrorHandling;
using CourseRegistration.Api.OpenApi;
using CourseRegistration.Core.Enums;
using CourseRegistration.Service.Registrations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CourseRegistration.Api.Controllers;

/// <summary>Enroll, drop, and waitlist for an offering.</summary>
/// <remarks>
/// For the Self-or-Admin operations, the check order is: request validation (400) → ownership (403) →
/// existence (404) → business rules (409/422), as in DESIGN.md §5.
/// </remarks>
[Route("api/offerings/{offeringId}")]
[Tags("Registrations")]
public sealed class RegistrationsController(
    IRegistrationService registrations,
    IAuthorizationService authorization) : ApiControllerBase
{
    private const string PositiveOfferingId = "offeringId must be a positive integer.";
    private const string PositiveLearnerId = "learnerId must be a positive integer.";

    /// <summary>Enroll a learner, or add them to the waitlist if the offering is full</summary>
    /// <remarks>
    /// **Access:** SelfOrAdmin. A `Learner` may enroll only their own `learnerId`; an `Admin` may enroll any learner.
    ///
    /// - Seat available and eligible → `201`, status `Enrolled`.
    /// - Full and eligible → `201`, status `Waitlisted` with `waitlistPosition`.
    /// - Already enrolled or waitlisted → `409`, no new record, current registration returned.
    /// - Prerequisites missing → `422`, not waitlisted.
    /// </remarks>
    /// <param name="offeringId">The offering id (a positive integer).</param>
    /// <param name="request">The learner to enroll.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="201">Registration created (enrolled or waitlisted).</response>
    /// <response code="400">`VALIDATION_FAILED`.</response>
    /// <response code="403">`FORBIDDEN`: a learner targeted another learner, or has no learner record.</response>
    /// <response code="404">`OFFERING_NOT_FOUND` or `LEARNER_NOT_FOUND`.</response>
    /// <response code="409">`ALREADY_ENROLLED` or `ALREADY_WAITLISTED` (with `currentRegistration`), or `CONCURRENCY_CONFLICT`.</response>
    /// <response code="422">`PREREQUISITES_NOT_MET` (with `missingPrerequisites`): the learner was not waitlisted.</response>
    [HttpPost("registrations")]
    [Access(AccessAttribute.SelfOrAdmin)]
    [Consumes("application/json")]
    [ProducesResponseType<RegistrationResponse>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, ProblemFactory.ProblemJson)]
    public async Task<ActionResult<RegistrationResponse>> Enroll(
        [FromRoute, Range(1, int.MaxValue, ErrorMessage = PositiveOfferingId)] int offeringId,
        [FromBody] EnrollRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var learnerId = request.LearnerId!.Value; // [Required] guarantees a value once validation has passed.

        if (await AuthorizeSelfOrAdminAsync(authorization, learnerId).ConfigureAwait(false) is { } forbidden)
        {
            return forbidden;
        }

        var result = await registrations.EnrollAsync(offeringId, learnerId, cancellationToken).ConfigureAwait(false);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetActiveRegistration), new { offeringId, learnerId }, result.Value.ToResponse())
            : ErrorResult(result.Error);
    }

    /// <summary>List registrations (roster and history) for an offering</summary>
    /// <remarks>**Access:** Admin.</remarks>
    /// <param name="offeringId">The offering id (a positive integer).</param>
    /// <param name="status">Filter by status. Omit to return all registrations, including history.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">Registrations, ordered by status then queue order or creation time.</response>
    /// <response code="400">`VALIDATION_FAILED`.</response>
    /// <response code="403">`FORBIDDEN`: the caller lacks the Admin role.</response>
    /// <response code="404">`OFFERING_NOT_FOUND`.</response>
    [HttpGet("registrations")]
    [Authorize(Policy = Policies.AdminOnly)]
    [Access(AccessAttribute.Admin)]
    [ProducesResponseType<IReadOnlyList<RegistrationResponse>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemFactory.ProblemJson)]
    public async Task<ActionResult<IReadOnlyList<RegistrationResponse>>> ListRegistrations(
        [FromRoute, Range(1, int.MaxValue, ErrorMessage = PositiveOfferingId)] int offeringId,
        [FromQuery] RegistrationStatus? status,
        CancellationToken cancellationToken)
    {
        var result = await registrations.ListAsync(offeringId, status, cancellationToken).ConfigureAwait(false);
        return result.IsSuccess ? Ok(result.Value.Select(r => r.ToResponse()).ToList()) : ErrorResult(result.Error);
    }

    /// <summary>Get the learner's active registration (and waitlist position)</summary>
    /// <remarks>**Access:** SelfOrAdmin.</remarks>
    /// <param name="offeringId">The offering id (a positive integer).</param>
    /// <param name="learnerId">The learner id (a positive integer).</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The active registration.</response>
    /// <response code="400">`VALIDATION_FAILED`.</response>
    /// <response code="403">`FORBIDDEN`: a learner targeted another learner.</response>
    /// <response code="404">`OFFERING_NOT_FOUND`, `LEARNER_NOT_FOUND`, or `NOT_REGISTERED` (no active registration).</response>
    [HttpGet("registrations/{learnerId}")]
    [Access(AccessAttribute.SelfOrAdmin)]
    [ProducesResponseType<RegistrationResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemFactory.ProblemJson)]
    public async Task<ActionResult<RegistrationResponse>> GetActiveRegistration(
        [FromRoute, Range(1, int.MaxValue, ErrorMessage = PositiveOfferingId)] int offeringId,
        [FromRoute, Range(1, int.MaxValue, ErrorMessage = PositiveLearnerId)] int learnerId,
        CancellationToken cancellationToken)
    {
        if (await AuthorizeSelfOrAdminAsync(authorization, learnerId).ConfigureAwait(false) is { } forbidden)
        {
            return forbidden;
        }

        var result = await registrations.GetActiveAsync(offeringId, learnerId, cancellationToken).ConfigureAwait(false);
        return result.IsSuccess ? Ok(result.Value.ToResponse()) : ErrorResult(result.Error);
    }

    /// <summary>Drop an enrolled learner (promotes from the waitlist), or remove a learner from the waitlist</summary>
    /// <remarks>
    /// **Access:** SelfOrAdmin.
    ///
    /// - Enrolled → `Dropped`. The seat opens and the earliest eligible waitlisted learner is promoted.
    ///   Ineligible learners at the head are skipped and removed.
    /// - Waitlisted → `LeftWaitlist`. No seat opens and no promotion happens.
    /// - No active registration (including a repeated drop) → `404 NOT_REGISTERED`, state unchanged.
    /// </remarks>
    /// <param name="offeringId">The offering id (a positive integer).</param>
    /// <param name="learnerId">The learner id (a positive integer).</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">Drop applied. The response lists every side effect.</response>
    /// <response code="400">`VALIDATION_FAILED`.</response>
    /// <response code="403">`FORBIDDEN`: a learner targeted another learner.</response>
    /// <response code="404">`OFFERING_NOT_FOUND`, `LEARNER_NOT_FOUND`, or `NOT_REGISTERED`.</response>
    /// <response code="409">`CONCURRENCY_CONFLICT` after bounded retries.</response>
    [HttpDelete("registrations/{learnerId}")]
    [Access(AccessAttribute.SelfOrAdmin)]
    [ProducesResponseType<DropResultResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, ProblemFactory.ProblemJson)]
    public async Task<ActionResult<DropResultResponse>> Drop(
        [FromRoute, Range(1, int.MaxValue, ErrorMessage = PositiveOfferingId)] int offeringId,
        [FromRoute, Range(1, int.MaxValue, ErrorMessage = PositiveLearnerId)] int learnerId,
        CancellationToken cancellationToken)
    {
        if (await AuthorizeSelfOrAdminAsync(authorization, learnerId).ConfigureAwait(false) is { } forbidden)
        {
            return forbidden;
        }

        var result = await registrations.DropAsync(offeringId, learnerId, cancellationToken).ConfigureAwait(false);
        return result.IsSuccess ? Ok(result.Value.ToResponse()) : ErrorResult(result.Error);
    }

    /// <summary>Get the waitlist in FIFO order</summary>
    /// <remarks>
    /// **Access:** Admin. Learners see their own position through
    /// `GET /api/offerings/{offeringId}/registrations/{learnerId}`.
    /// </remarks>
    /// <param name="offeringId">The offering id (a positive integer).</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">Waitlist entries; position 1 is promoted next if eligible.</response>
    /// <response code="400">`VALIDATION_FAILED`.</response>
    /// <response code="403">`FORBIDDEN`: the caller lacks the Admin role.</response>
    /// <response code="404">`OFFERING_NOT_FOUND`.</response>
    [HttpGet("waitlist")]
    [Authorize(Policy = Policies.AdminOnly)]
    [Access(AccessAttribute.Admin)]
    [ProducesResponseType<WaitlistResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemFactory.ProblemJson)]
    public async Task<ActionResult<WaitlistResponse>> GetWaitlist(
        [FromRoute, Range(1, int.MaxValue, ErrorMessage = PositiveOfferingId)] int offeringId,
        CancellationToken cancellationToken)
    {
        var result = await registrations.GetWaitlistAsync(offeringId, cancellationToken).ConfigureAwait(false);
        return result.IsSuccess ? Ok(result.Value.ToResponse()) : ErrorResult(result.Error);
    }
}
