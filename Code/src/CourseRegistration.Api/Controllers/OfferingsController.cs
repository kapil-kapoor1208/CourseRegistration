using System.ComponentModel.DataAnnotations;
using CourseRegistration.Api.Authorization;
using CourseRegistration.Api.Contracts;
using CourseRegistration.Api.ErrorHandling;
using CourseRegistration.Api.OpenApi;
using CourseRegistration.Service.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CourseRegistration.Api.Controllers;

/// <summary>Offerings of courses, with capacity and derived seat counts.</summary>
/// <remarks>
/// Route ids carry no route constraint on purpose: a malformed id is a <c>400</c>, not a routing <c>404</c> (D-031).
/// </remarks>
[Route("api/offerings")]
[Tags("Catalog")]
public sealed class OfferingsController(ICatalogService catalog) : ApiControllerBase
{
    /// <summary>List offerings with seat counts</summary>
    /// <remarks>**Access:** Any.</remarks>
    /// <param name="courseCode">Only offerings of this course (case-insensitive).</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">Offerings, ordered by id.</response>
    [HttpGet]
    [Access(AccessAttribute.Any)]
    [ProducesResponseType<IReadOnlyList<OfferingResponse>>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<IReadOnlyList<OfferingResponse>>> ListOfferings([FromQuery] string? courseCode, CancellationToken cancellationToken)
    {
        var offerings = await catalog.ListOfferingsAsync(courseCode, cancellationToken).ConfigureAwait(false);
        return Ok(offerings.Select(o => o.ToResponse()).ToList());
    }

    /// <summary>Create an offering of a course</summary>
    /// <remarks>**Access:** Admin. Capacity is 1–1000 and cannot be changed later.</remarks>
    /// <param name="request">The offering to create.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="201">Offering created.</response>
    /// <response code="400">`VALIDATION_FAILED`.</response>
    /// <response code="403">`FORBIDDEN`: the caller lacks the Admin role.</response>
    /// <response code="404">`COURSE_NOT_FOUND`.</response>
    [HttpPost]
    [Authorize(Policy = Policies.AdminOnly)]
    [Access(AccessAttribute.Admin)]
    [Consumes("application/json")]
    [ProducesResponseType<OfferingResponse>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemFactory.ProblemJson)]
    public async Task<ActionResult<OfferingResponse>> CreateOffering([FromBody] CreateOfferingRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var result = await catalog.CreateOfferingAsync(
            new CreateOfferingCommand(request.CourseCode, request.Term, request.Capacity ?? 0),
            cancellationToken).ConfigureAwait(false);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetOffering), new { offeringId = result.Value.Id }, result.Value.ToResponse())
            : ErrorResult(result.Error);
    }

    /// <summary>Get an offering with capacity, enrolled, and waitlist counts</summary>
    /// <remarks>**Access:** Any.</remarks>
    /// <param name="offeringId">The offering id (a positive integer).</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The offering.</response>
    /// <response code="400">`VALIDATION_FAILED`: the id is not a positive integer.</response>
    /// <response code="404">`OFFERING_NOT_FOUND`.</response>
    [HttpGet("{offeringId}")]
    [Access(AccessAttribute.Any)]
    [ProducesResponseType<OfferingResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, ProblemFactory.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemFactory.ProblemJson)]
    public async Task<ActionResult<OfferingResponse>> GetOffering(
        [FromRoute, Range(1, int.MaxValue, ErrorMessage = "offeringId must be a positive integer.")] int offeringId,
        CancellationToken cancellationToken)
    {
        var result = await catalog.GetOfferingAsync(offeringId, cancellationToken).ConfigureAwait(false);
        return result.IsSuccess ? Ok(result.Value.ToResponse()) : ErrorResult(result.Error);
    }
}
